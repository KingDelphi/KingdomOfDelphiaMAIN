-- Kingdom of Delphia - Commit 36: reembolsos y disputas
-- Pegar TODO en Supabase > SQL Editor > New query > Run. Se puede correr mas de una vez.
-- Requiere el SQL del commit 34 (pagos).
--
-- Reglas:
--   * Reembolso TOTAL en Stripe  -> se quita lo entregado y la compra queda 'refunded'.
--   * Disputa (contracargo) abierta -> se quita lo entregado y la compra queda 'disputed'.
--   * Disputa GANADA -> se devuelve lo entregado y la compra vuelve a 'delivered'.
--   * Reembolso parcial -> no se quita nada (lo decides tu a mano).
--   * Si el jugador ya uso scrolls, esos no se pueden deshacer: se quitan solo los que quedaban y se anota en 'note'.

alter table public.purchases add column if not exists payment_intent text;
alter table public.purchases add column if not exists note text;
create index if not exists purchases_payment_intent_idx on public.purchases (payment_intent);
alter table public.premium_grants add column if not exists purchase_id bigint;
create index if not exists premium_grants_purchase_idx on public.premium_grants (purchase_id);

-- fulfill_purchase ahora guarda el pago (payment_intent) y vincula los scrolls con la compra
drop function if exists public.fulfill_purchase(text, uuid, text, int, text);
create or replace function public.fulfill_purchase(p_session text, p_user uuid, p_product text, p_amount int, p_currency text, p_payment_intent text default null)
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
  perform pg_advisory_xact_lock(hashtext(p_user::text));

  insert into public.purchases (user_id, stripe_session_id, product, amount_total, currency, status, payment_intent)
  values (p_user, p_session, p_product, p_amount, p_currency, 'processing', p_payment_intent)
  on conflict (stripe_session_id) do nothing
  returning id into inserted_id;
  if inserted_id is null then return 'already_processed'; end if;

  qty := case p_product when 'scroll_1' then 1 when 'scroll_3' then 3 when 'scroll_5' then 5 when 'scroll_10' then 10 when 'scroll_20' then 20 else null end;
  if qty is not null then
    begin
      perform public.grant_life_scrolls(p_user, 'custom', 'purchase', qty);
    exception when others then
      perform public.grant_life_scrolls(p_user, 'custom', 'gift', qty);
      st := 'delivered_over_limit';
    end;
    update public.premium_grants set purchase_id = inserted_id
     where id = (select max(id) from public.premium_grants where user_id = p_user and item = 'life_scroll');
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
revoke all on function public.fulfill_purchase(text, uuid, text, int, text, text) from public, anon, authenticated;
grant execute on function public.fulfill_purchase(text, uuid, text, int, text, text) to service_role;

-- Quitar lo entregado (reembolso o disputa). p_reason: 'refunded' o 'disputed'.
create or replace function public.revoke_purchase(p_payment_intent text, p_reason text)
returns text
language plpgsql
security definer
set search_path = public
as $$
declare
  pr public.purchases%rowtype;
  bname text;
  used int := 0;
begin
  if p_reason not in ('refunded', 'disputed') then raise exception 'invalid reason'; end if;
  select * into pr from public.purchases where payment_intent = p_payment_intent for update;
  if not found then return 'not_found'; end if;
  if pr.status in ('refunded', 'disputed') then return 'already_revoked'; end if;

  perform pg_advisory_xact_lock(hashtext(pr.user_id::text));

  if pr.product like 'scroll_%' then
    select coalesce(sum(quantity - remaining), 0) into used from public.premium_grants where purchase_id = pr.id;
    update public.premium_grants set remaining = 0 where purchase_id = pr.id;
    update public.purchases set status = p_reason, note = case when used > 0 then 'scrolls_already_used:' || used else null end where id = pr.id;
  else
    bname := case pr.product when 'backpack_traveler' then 'Traveler''s Backpack' when 'backpack_explorer' then 'Explorer''s Backpack' when 'backpack_hoarder' then 'Hoarder''s Backpack' else null end;
    if bname is not null and pr.status = 'delivered' then
      delete from public.account_backpacks where user_id = pr.user_id and backpack = bname and source = 'purchase';
    end if;
    update public.purchases set status = p_reason where id = pr.id;
  end if;
  return p_reason;
end;
$$;
revoke all on function public.revoke_purchase(text, text) from public, anon, authenticated;
grant execute on function public.revoke_purchase(text, text) to service_role;

-- Devolver lo entregado si se GANA la disputa
create or replace function public.restore_purchase(p_payment_intent text)
returns text
language plpgsql
security definer
set search_path = public
as $$
declare
  pr public.purchases%rowtype;
  qty int;
  bname text;
begin
  select * into pr from public.purchases where payment_intent = p_payment_intent for update;
  if not found then return 'not_found'; end if;
  if pr.status <> 'disputed' then return 'not_disputed'; end if;

  perform pg_advisory_xact_lock(hashtext(pr.user_id::text));

  qty := case pr.product when 'scroll_1' then 1 when 'scroll_3' then 3 when 'scroll_5' then 5 when 'scroll_10' then 10 when 'scroll_20' then 20 else null end;
  if qty is not null then
    perform public.grant_life_scrolls(pr.user_id, 'custom', 'gift', qty);
    update public.premium_grants set purchase_id = pr.id
     where id = (select max(id) from public.premium_grants where user_id = pr.user_id and item = 'life_scroll');
  else
    bname := case pr.product when 'backpack_traveler' then 'Traveler''s Backpack' when 'backpack_explorer' then 'Explorer''s Backpack' when 'backpack_hoarder' then 'Hoarder''s Backpack' else null end;
    if bname is not null then perform public.grant_backpack(pr.user_id, bname, 'purchase'); end if;
  end if;
  update public.purchases set status = 'delivered', note = 'restored_after_dispute_won' where id = pr.id;
  return 'restored';
end;
$$;
revoke all on function public.restore_purchase(text) from public, anon, authenticated;
grant execute on function public.restore_purchase(text) to service_role;

-- Revisar compras con algo raro (solo tu, desde el SQL Editor):
-- select * from public.purchases where status <> 'delivered' or note is not null order by created_at desc;
