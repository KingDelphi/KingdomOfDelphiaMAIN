-- Kingdom of Delphia - Commit 32: borrar cuenta (el usuario borra SU PROPIA cuenta)
-- Pegar TODO en Supabase > SQL Editor > Run. Se puede correr mas de una vez.
-- Borra el usuario; sus datos (perfil, progreso, pergaminos, mochilas) se borran en cascada.
create or replace function public.delete_my_account()
returns void
language plpgsql
security definer
set search_path = public
as $$
declare uid uuid := auth.uid();
begin
  if uid is null then raise exception 'not signed in'; end if;
  delete from public.player_data where user_id = uid;
  delete from auth.users where id = uid;
end;
$$;
revoke all on function public.delete_my_account() from public, anon;
grant execute on function public.delete_my_account() to authenticated;
