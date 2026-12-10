-- Kingdom of Delphia - Commit 37: bloqueo de cuentas y herramientas de administrador
-- Pegar TODO en Supabase > SQL Editor > New query > Run. Se puede correr mas de una vez.
-- Requiere los SQL de los commits 14 a 36.
--
-- Como funciona el bloqueo:
--   * Usa la funcion de bloqueo de Supabase Auth (auth.users.banned_until): una cuenta bloqueada NO puede iniciar
--     sesion ni renovar su sesion. Al bloquear, se cierran sus sesiones abiertas.
--   * Ademas, un candado en la tabla de progreso impide guardar datos a una cuenta bloqueada
--     (el aviso de la sesion que siga viva termina en 1 hora como maximo).
--   * Todo esto lo usas SOLO tu, desde el SQL Editor. Los jugadores no pueden llamar estas funciones.

-- Registro de acciones de administrador
create table if not exists public.admin_actions (
  id bigint generated always as identity primary key,
  user_id uuid,
  action text not null,
  reason text,
  created_at timestamptz not null default now()
);
alter table public.admin_actions enable row level security;
revoke all on public.admin_actions from anon, authenticated;

-- Candado: una cuenta bloqueada no puede guardar progreso
create or replace function public.block_banned_saves()
returns trigger
language plpgsql
security definer
set search_path = public
as $$
begin
  if exists (select 1 from auth.users where id = new.user_id and banned_until is not null and banned_until > now()) then
    raise exception 'account suspended';
  end if;
  return new;
end;
$$;
drop trigger if exists player_data_block_banned on public.player_data;
create trigger player_data_block_banned before insert or update on public.player_data
  for each row execute function public.block_banned_saves();

-- Bloquear una cuenta. p_hours = null -> permanente. Ejemplo: select public.admin_ban('correo@x.com', 72, 'cheating');
create or replace function public.admin_ban(p_email text, p_hours int default null, p_reason text default null)
returns text
language plpgsql
security definer
set search_path = public
as $$
declare uid uuid;
begin
  select id into uid from auth.users where lower(email) = lower(p_email);
  if uid is null then return 'user not found'; end if;
  update auth.users
     set banned_until = case when p_hours is null then now() + interval '100 years' else now() + make_interval(hours => p_hours) end
   where id = uid;
  delete from auth.sessions where user_id = uid;   -- cierra sus sesiones (los refresh tokens se borran en cascada)
  insert into public.admin_actions (user_id, action, reason) values (uid, 'ban', coalesce(p_reason, '') || case when p_hours is null then ' (permanent)' else ' (' || p_hours || 'h)' end);
  return 'banned';
end;
$$;
revoke all on function public.admin_ban(text, int, text) from public, anon, authenticated;

-- Desbloquear
create or replace function public.admin_unban(p_email text)
returns text
language plpgsql
security definer
set search_path = public
as $$
declare uid uuid;
begin
  select id into uid from auth.users where lower(email) = lower(p_email);
  if uid is null then return 'user not found'; end if;
  update auth.users set banned_until = null where id = uid;
  insert into public.admin_actions (user_id, action) values (uid, 'unban');
  return 'unbanned';
end;
$$;
revoke all on function public.admin_unban(text) from public, anon, authenticated;

-- Ficha de una cuenta (por correo o por nombre de jugador)
create or replace function public.admin_user_info(p_search text)
returns jsonb
language plpgsql
security definer
set search_path = public
as $$
declare uid uuid; r jsonb;
begin
  select u.id into uid from auth.users u left join public.profiles p on p.user_id = u.id
   where lower(u.email) = lower(p_search) or lower(p.username) = lower(p_search) limit 1;
  if uid is null then return jsonb_build_object('error', 'user not found'); end if;
  select jsonb_build_object(
    'user_id', u.id,
    'email', u.email,
    'username', (select username from public.profiles where user_id = u.id),
    'created_at', u.created_at,
    'last_sign_in', u.last_sign_in_at,
    'banned_until', u.banned_until,
    'life_scrolls', (select coalesce(sum(remaining), 0) from public.premium_grants where user_id = u.id and item = 'life_scroll' and expires_at > now()),
    'backpacks', (select coalesce(jsonb_agg(backpack), '[]'::jsonb) from public.account_backpacks where user_id = u.id),
    'purchases', (select coalesce(jsonb_agg(jsonb_build_object('product', product, 'amount', amount_total, 'currency', currency, 'status', status, 'note', note, 'at', created_at) order by created_at desc), '[]'::jsonb) from public.purchases where user_id = u.id),
    'saved_entries', (select count(*) from public.player_data where user_id = u.id),
    'admin_actions', (select coalesce(jsonb_agg(jsonb_build_object('action', action, 'reason', reason, 'at', created_at) order by created_at desc), '[]'::jsonb) from public.admin_actions where user_id = u.id)
  ) into r from auth.users u where u.id = uid;
  return r;
end;
$$;
revoke all on function public.admin_user_info(text) from public, anon, authenticated;

-- ---------------------------------------------------------------
-- COMO USARLO (cambia el correo o el nombre; NO se ejecuta solo):
--   Ver una cuenta:        select public.admin_user_info('correo@x.com');   (o el nombre de jugador)
--   Bloquear 72 horas:     select public.admin_ban('correo@x.com', 72, 'cheating');
--   Bloquear para siempre: select public.admin_ban('correo@x.com', null, 'repeated cheating');
--   Desbloquear:           select public.admin_unban('correo@x.com');
--   Regalar scrolls:       select public.grant_life_scrolls((select id from auth.users where email='correo@x.com'), 'quintet', 'gift');
--   Regalar mochila:       select public.grant_backpack((select id from auth.users where email='correo@x.com'), 'Traveler''s Backpack', 'gift');
--   Compras raras:         select * from public.purchases where status <> 'delivered' or note is not null order by created_at desc;
--   Ver bloqueados:        select email, banned_until from auth.users where banned_until > now();
