-- Kingdom of Delphia - Commit 42: interruptor de la tienda (comprar abierto / cerrado)
-- Pegar TODO en Supabase > SQL Editor > New query > Run. Se puede correr mas de una vez.
-- Requiere los SQL de los commits 31 (app_config), 34 (pagos) y 39 (limite de uso).
-- La tienda sigue mostrandose completa en el juego; solo se bloquea el PAGO cuando esta cerrada.
-- IMPORTANTE: esto CIERRA la tienda ahora mismo. Para poder probar tus propias compras, agrega tu correo (abajo).

insert into public.app_config (key, value) values
  ('store_open', 'false'),
  ('store_testers', '')
on conflict (key) do nothing;

create or replace function public.check_can_buy(p_product text)
returns text
language plpgsql
volatile
security definer
set search_path = public
as $$
declare
  uid uuid := auth.uid();
  qty int;
  bname text;
  bought int;
  recent int;
  v_open text;
  v_email text;
  v_testers text;
begin
  if uid is null then return 'invalid'; end if;

  -- Tienda cerrada? Solo pasan los correos de store_testers
  select value into v_open from public.app_config where key = 'store_open';
  if coalesce(v_open, 'false') <> 'true' then
    select lower(email) into v_email from auth.users where id = uid;
    select lower(replace(coalesce(value, ''), ' ', '')) into v_testers from public.app_config where key = 'store_testers';
    if v_email is null or position(',' || v_email || ',' in ',' || coalesce(v_testers, '') || ',') = 0 then
      return 'store_closed';
    end if;
  end if;

  delete from public.checkout_attempts where created_at < now() - interval '1 day';
  select count(*) into recent from public.checkout_attempts where user_id = uid and created_at > now() - interval '10 minutes';
  if recent >= 8 then return 'rate_limited'; end if;
  insert into public.checkout_attempts (user_id) values (uid);

  qty := case p_product when 'scroll_1' then 1 when 'scroll_3' then 3 when 'scroll_5' then 5 when 'scroll_10' then 10 when 'scroll_20' then 20 else null end;
  if qty is not null then
    select coalesce(sum(quantity), 0) into bought from public.premium_grants
     where user_id = uid and item = 'life_scroll' and source = 'purchase'
       and created_at >= (date_trunc('month', now() at time zone 'utc') at time zone 'utc');
    if bought + qty > 20 then return 'limit'; end if;
    return 'ok';
  end if;
  bname := case p_product when 'backpack_traveler' then 'Traveler''s Backpack' when 'backpack_explorer' then 'Explorer''s Backpack' when 'backpack_hoarder' then 'Hoarder''s Backpack' else null end;
  if bname is null then return 'invalid'; end if;
  if exists (select 1 from public.account_backpacks where user_id = uid and backpack = bname) then return 'owned'; end if;
  return 'ok';
end;
$$;
revoke all on function public.check_can_buy(text) from public, anon;
grant execute on function public.check_can_buy(text) to authenticated;

-- ---------------------------------------------------------------
-- COMO USARLO (corre solo la linea que necesites):
--
-- Dejarte a ti (y a quien quieras) comprar aunque este cerrada. Pon correos de cuentas del JUEGO, separados por coma:
--   update public.app_config set value = 'tucorreo@gmail.com' where key = 'store_testers';
--
-- ABRIR la tienda para todos:
--   update public.app_config set value = 'true' where key = 'store_open';
--
-- CERRARLA otra vez:
--   update public.app_config set value = 'false' where key = 'store_open';
