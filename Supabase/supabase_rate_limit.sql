-- Kingdom of Delphia - Commit 39 (parte 2): limite de uso al pago
-- Pegar en Supabase > SQL Editor > Run. Se puede correr mas de una vez. Requiere el SQL del commit 34.
-- Cada jugador puede pedir como maximo 8 pagos cada 10 minutos (evita abusar del servidor y de Stripe).

create table if not exists public.checkout_attempts (
  id bigint generated always as identity primary key,
  user_id uuid not null references auth.users(id) on delete cascade,
  created_at timestamptz not null default now()
);
create index if not exists checkout_attempts_user_idx on public.checkout_attempts (user_id, created_at);
alter table public.checkout_attempts enable row level security;
revoke all on public.checkout_attempts from anon, authenticated;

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
begin
  if uid is null then return 'invalid'; end if;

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
