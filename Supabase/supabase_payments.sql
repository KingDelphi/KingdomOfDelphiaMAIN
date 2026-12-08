-- Kingdom of Delphia - Commit 34: pagos con Stripe (entrega automatica de lo comprado)
-- Pegar TODO en Supabase > SQL Editor > New query > Run. Se puede correr mas de una vez.
-- Requiere los SQL de los commits 20, 29 y 33.
--
-- Productos: scroll_1, scroll_3, scroll_5, scroll_10, scroll_20, backpack_traveler, backpack_explorer, backpack_hoarder

create table if not exists public.purchases (
  id bigint generated always as identity primary key,
  user_id uuid not null references auth.users(id) on delete cascade,
  stripe_session_id text not null unique,
  product text not null,
  amount_total int,
  currency text,
  status text not null default 'delivered',
  created_at timestamptz not null default now()
);
alter table public.purchases enable row level security;
revoke all on public.purchases from anon, authenticated;
grant select on public.purchases to authenticated;
drop policy if exists "purchases select own" on public.purchases;
create policy "purchases select own" on public.purchases for select to authenticated using (user_id = auth.uid());

-- Se puede comprar esto? ('ok' | 'limit' | 'owned' | 'invalid'). La llama la funcion que crea el pago, con el usuario.
create or replace function public.check_can_buy(p_product text)
returns text
language plpgsql
stable
security definer
set search_path = public
as $$
declare
  uid uuid := auth.uid();
  qty int;
  bname text;
  bought int;
begin
  if uid is null then return 'invalid'; end if;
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

-- Entrega UNA vez por pago (la llama solo el aviso verificado de Stripe, con la llave interna de Supabase)
create or replace function public.fulfill_purchase(p_session text, p_user uuid, p_product text, p_amount int, p_currency text)
returns text
language plpgsql
security definer
set search_path = public
as $$
declare
  qty int;
  bname text;
  st text := 'delivered';
  inserted_id bigint;
begin
  insert into public.purchases (user_id, stripe_session_id, product, amount_total, currency, status)
  values (p_user, p_session, p_product, p_amount, p_currency, 'processing')
  on conflict (stripe_session_id) do nothing
  returning id into inserted_id;
  if inserted_id is null then return 'already_processed'; end if;

  qty := case p_product when 'scroll_1' then 1 when 'scroll_3' then 3 when 'scroll_5' then 5 when 'scroll_10' then 10 when 'scroll_20' then 20 else null end;
  if qty is not null then
    begin
      perform public.grant_life_scrolls(p_user, 'custom', 'purchase', qty);
    exception when others then
      -- Pago ya hecho pero se paso del limite mensual: se entrega igual como regalo y se marca para revisar
      perform public.grant_life_scrolls(p_user, 'custom', 'gift', qty);
      st := 'delivered_over_limit';
    end;
  else
    bname := case p_product when 'backpack_traveler' then 'Traveler''s Backpack' when 'backpack_explorer' then 'Explorer''s Backpack' when 'backpack_hoarder' then 'Hoarder''s Backpack' else null end;
    if bname is null then
      update public.purchases set status = 'unknown_product' where id = inserted_id;
      return 'unknown_product';
    end if;
    if exists (select 1 from public.account_backpacks where user_id = p_user and backpack = bname) then
      st := 'duplicate_backpack';
    else
      perform public.grant_backpack(p_user, bname, 'purchase');
    end if;
  end if;

  update public.purchases set status = st where id = inserted_id;
  return st;
end;
$$;
revoke all on function public.fulfill_purchase(text, uuid, text, int, text) from public, anon, authenticated;
grant execute on function public.fulfill_purchase(text, uuid, text, int, text) to service_role;

-- Revisar compras que necesitan atencion (solo tu, desde el SQL Editor):
-- select * from public.purchases where status <> 'delivered' order by created_at desc;
