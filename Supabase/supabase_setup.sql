-- Kingdom of Delphia - Commit 14: cuentas con correo y nombre de jugador unico
-- Pegar TODO esto en Supabase > SQL Editor > New query > Run. Se puede correr mas de una vez sin problema.

-- 1) Tabla de perfiles: un nombre de jugador por cuenta
create table if not exists public.profiles (
  user_id uuid primary key references auth.users(id) on delete cascade,
  username text not null,
  created_at timestamptz not null default now(),
  constraint username_format check (username ~ '^[A-Za-z0-9]{3,16}$')
);

-- Nombre unico sin importar mayusculas ("Pepe" y "pepe" son el mismo)
create unique index if not exists profiles_username_lower_idx on public.profiles (lower(username));

-- 2) Seguridad: cada jugador solo puede LEER su propio perfil. Nadie puede escribir desde el juego.
alter table public.profiles enable row level security;
drop policy if exists "Users can read their own profile" on public.profiles;
create policy "Users can read their own profile"
  on public.profiles for select to authenticated
  using (auth.uid() = user_id);

-- Permiso de lectura para jugadores con sesion iniciada (sin esto la API no deja leer la tabla).
-- La politica de arriba sigue limitando a que solo vean su propio perfil.
grant select on public.profiles to authenticated;

-- 3) Al crear una cuenta, el servidor crea su perfil con el nombre elegido
create or replace function public.handle_new_user()
returns trigger
language plpgsql
security definer
set search_path = public
as $$
begin
  insert into public.profiles (user_id, username)
  values (new.id, new.raw_user_meta_data ->> 'username');
  return new;
end;
$$;

drop trigger if exists on_auth_user_created on auth.users;
create trigger on_auth_user_created
  after insert on auth.users
  for each row execute function public.handle_new_user();

-- 4) Pregunta "este nombre esta libre?" (la usa la pantalla de registro)
create or replace function public.username_available(p_name text)
returns boolean
language sql
security definer
set search_path = public
stable
as $$
  select not exists (select 1 from public.profiles where lower(username) = lower(p_name));
$$;

revoke all on function public.username_available(text) from public;
grant execute on function public.username_available(text) to anon, authenticated;

-- 5) Solo si alguna cuenta quedo sin perfil (por ejemplo, creada antes de correr este archivo)
insert into public.profiles (user_id, username)
select u.id, u.raw_user_meta_data ->> 'username'
from auth.users u
where not exists (select 1 from public.profiles p where p.user_id = u.id)
  and (u.raw_user_meta_data ->> 'username') is not null;