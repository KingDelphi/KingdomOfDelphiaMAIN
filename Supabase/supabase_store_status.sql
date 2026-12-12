-- Kingdom of Delphia - Commit 42 (parte 2): el juego pregunta si la tienda esta abierta para ESTE jugador
-- Pegar en Supabase > SQL Editor > Run. Se puede correr mas de una vez. Requiere supabase_store_switch.sql.
create or replace function public.store_open_for_me()
returns boolean
language plpgsql
stable
security definer
set search_path = public
as $$
declare
  uid uuid := auth.uid();
  v_open text;
  v_email text;
  v_testers text;
begin
  if uid is null then return false; end if;
  select value into v_open from public.app_config where key = 'store_open';
  if coalesce(v_open, 'false') = 'true' then return true; end if;
  select lower(email) into v_email from auth.users where id = uid;
  select lower(replace(coalesce(value, ''), ' ', '')) into v_testers from public.app_config where key = 'store_testers';
  return v_email is not null and position(',' || v_email || ',' in ',' || coalesce(v_testers, '') || ',') > 0;
end;
$$;
revoke all on function public.store_open_for_me() from public, anon;
grant execute on function public.store_open_for_me() to authenticated;
