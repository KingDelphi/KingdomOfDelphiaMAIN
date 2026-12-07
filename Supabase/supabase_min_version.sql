-- Kingdom of Delphia - Commit 31: version minima del cliente
-- Pegar TODO en Supabase > SQL Editor > New query > Run. Se puede correr mas de una vez.

create table if not exists public.app_config (
  key text primary key,
  value text not null
);
alter table public.app_config enable row level security;
revoke all on public.app_config from anon, authenticated;

insert into public.app_config (key, value) values
  ('min_version', '0.0.0'),
  ('download_url', 'https://itch.io'),
  ('update_message', 'A new version of Kingdom of Delphia is available. Please update to keep playing.')
on conflict (key) do nothing;

-- El juego la llama ANTES de iniciar sesion (por eso anon puede ejecutarla)
create or replace function public.min_client_version()
returns jsonb
language sql
stable
security definer
set search_path = public
as $$
  select jsonb_build_object(
    'min_version',    coalesce((select value from public.app_config where key = 'min_version'), '0.0.0'),
    'download_url',   coalesce((select value from public.app_config where key = 'download_url'), ''),
    'message',        coalesce((select value from public.app_config where key = 'update_message'), '')
  );
$$;
revoke all on function public.min_client_version() from public;
grant execute on function public.min_client_version() to anon, authenticated;

-- ---------------------------------------------------------------
-- PARA EXIGIR UNA VERSION NUEVA (cuando saques una actualizacion), cambia el numero y corre solo esto:
-- update public.app_config set value = '0.2.0' where key = 'min_version';
-- Para poner tu enlace de descarga:
-- update public.app_config set value = 'https://TU-USUARIO.itch.io/tu-juego' where key = 'download_url';
-- Para quitar el bloqueo: poner min_version en '0.0.0'.
