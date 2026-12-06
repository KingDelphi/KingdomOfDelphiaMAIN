-- Kingdom of Delphia - Commit 20: Life Scroll (revivir heroes con permadeath) en el servidor
-- Pegar TODO en Supabase > SQL Editor > New query > Run. Se puede correr mas de una vez.
-- Requiere haber corrido antes los SQL de los commits 14-19.
--
-- REGLAS (todas se pueden cambiar abajo):
--   * Paquetes: single = 1 pergamino, trio = 3, quintet = 5.
--   * Limite de COMPRA: 10 pergaminos por mes calendario (UTC) por cuenta. Regalos del admin no cuentan.
--   * Caducidad: cada paquete vence 30 dias despues de entregarse. Lo que sobra desaparece.
--   * Se gasta primero el pergamino que vence antes.
--   * Revivir: solo quita la marca de muerte. NO hay penalizacion extra de XP: el heroe ya pago la
--     penalizacion normal de muerte (20% del nivel actual) cuando murio, y eso ya esta guardado.
--     El heroe conserva el nivel y la XP con los que murio, y reaparece en su ultima taberna (lo hace el juego).

-- ---------- Tablas ----------
create table if not exists public.premium_grants (
  id bigint generated always as identity primary key,
  user_id uuid not null references auth.users(id) on delete cascade,
  item text not null check (item in ('life_scroll')),
  quantity int not null check (quantity > 0),
  remaining int not null check (remaining >= 0),
  pack text not null,
  source text not null check (source in ('purchase', 'gift', 'admin')),
  created_at timestamptz not null default now(),
  expires_at timestamptz not null
);
create index if not exists premium_grants_user_idx on public.premium_grants (user_id, item, expires_at);

alter table public.premium_grants enable row level security;
drop policy if exists "Read own grants" on public.premium_grants;
create policy "Read own grants" on public.premium_grants
  for select to authenticated using (auth.uid() = user_id);
revoke all on public.premium_grants from anon, authenticated;
grant select on public.premium_grants to authenticated;

-- Historial de usos (soporte y anti-abuso). Nadie del juego lo lee ni escribe.
create table if not exists public.scroll_uses (
  id bigint generated always as identity primary key,
  user_id uuid not null references auth.users(id) on delete cascade,
  server text not null,
  hero text not null,
  old_level int,
  new_level int,
  used_at timestamptz not null default now()
);
alter table public.scroll_uses enable row level security;
revoke all on public.scroll_uses from anon, authenticated;

-- ---------- Entregar pergaminos (SOLO tu, desde el SQL Editor, o un cobro verificado en el futuro) ----------
create or replace function public.grant_life_scrolls(p_user uuid, p_pack text, p_source text default 'admin', p_quantity int default null)
returns int
language plpgsql
security definer
set search_path = public
as $$
declare
  qty int;
  bought int;
  month_cap constant int := 10;
begin
  qty := case p_pack when 'single' then 1 when 'trio' then 3 when 'quintet' then 5 when 'custom' then p_quantity else null end;
  if qty is null or qty < 1 or qty > 50 then
    raise exception 'invalid pack';
  end if;
  if p_source not in ('purchase', 'gift', 'admin') then
    raise exception 'invalid source';
  end if;

  if p_source = 'purchase' then
    select coalesce(sum(quantity), 0) into bought
      from public.premium_grants
     where user_id = p_user and item = 'life_scroll' and source = 'purchase'
       and created_at >= (date_trunc('month', now() at time zone 'utc') at time zone 'utc');
    if bought + qty > month_cap then
      raise exception 'monthly purchase limit reached';
    end if;
  end if;

  insert into public.premium_grants (user_id, item, quantity, remaining, pack, source, expires_at)
  values (p_user, 'life_scroll', qty, qty, p_pack, p_source, now() + interval '30 days');

  return qty;
end;
$$;
revoke all on function public.grant_life_scrolls(uuid, text, text, int) from public, anon, authenticated;

-- ---------- Cuantos pergaminos tengo y cuando vence el proximo ----------
create or replace function public.life_scroll_info()
returns jsonb
language sql
stable
security definer
set search_path = public
as $$
  select jsonb_build_object(
    'balance', coalesce(sum(remaining), 0),
    'next_expiry', min(expires_at) filter (where remaining > 0)
  )
  from public.premium_grants
  where user_id = auth.uid() and item = 'life_scroll' and expires_at > now();
$$;
revoke all on function public.life_scroll_info() from public;
grant execute on function public.life_scroll_info() to authenticated;

-- ---------- Usar un pergamino para revivir ----------
create or replace function public.use_life_scroll(p_server text, p_hero text)
returns jsonb
language plpgsql
security definer
set search_path = public
as $$
declare
  uid uuid := auth.uid();
  uname text;
  dead_key text;
  prog_key text;
  gid bigint;
  pv jsonb;
  lvl int; new_lvl int;
  left_scrolls int;
begin
  if uid is null then
    raise exception 'not authenticated';
  end if;
  if p_server is null or p_hero is null or char_length(p_server) > 100 or char_length(p_hero) > 100
     or p_server ~ '[[:cntrl:]]' or p_hero ~ '[[:cntrl:]]' then
    raise exception 'invalid request';
  end if;
  if p_hero not in ('Tres Deseos', 'Esqueletico', 'Lobin', 'La Momia Verdulera', 'Cerebrito',
                    'El Clerigo de la Cruz', 'El Soldado Bigotes', 'El Guardia de Acero', 'El Ninja de la Oscuridad') then
    raise exception 'invalid hero';
  end if;

  select username into uname from public.profiles where user_id = uid;
  if uname is null then
    raise exception 'no profile';
  end if;

  -- 1) El heroe debe estar muerto
  dead_key := 'HeroDead_' || p_server || '_' || uname || '_' || p_hero;
  perform 1 from public.player_data where user_id = uid and key = dead_key for update;
  if not found then
    raise exception 'hero is not dead';
  end if;

  -- 2) Gastar el pergamino que vence primero
  select id into gid from public.premium_grants
   where user_id = uid and item = 'life_scroll' and remaining > 0 and expires_at > now()
   order by expires_at, id
   limit 1
   for update;
  if gid is null then
    raise exception 'no life scrolls';
  end if;
  update public.premium_grants set remaining = remaining - 1 where id = gid;

  -- 3) Quitar la marca de muerte
  delete from public.player_data where user_id = uid and key = dead_key;

  -- 4) Sin penalizacion extra: solo se anota el nivel actual para el registro
  prog_key := 'HeroProgress_' || p_server || '_' || uname || '_' || p_hero;
  select value::jsonb into pv from public.player_data where user_id = uid and key = prog_key;
  lvl := null;
  if pv is not null then
    lvl := coalesce((pv ->> 'level')::int, 1);
  end if;
  new_lvl := lvl;

  insert into public.scroll_uses (user_id, server, hero, old_level, new_level)
  values (uid, p_server, p_hero, lvl, new_lvl);

  select coalesce(sum(remaining), 0)::int into left_scrolls
    from public.premium_grants
   where user_id = uid and item = 'life_scroll' and expires_at > now();

  return jsonb_build_object('ok', true, 'hero', p_hero, 'old_level', lvl, 'new_level', new_lvl, 'scrolls_left', left_scrolls);
end;
$$;
revoke all on function public.use_life_scroll(text, text) from public;
grant execute on function public.use_life_scroll(text, text) to authenticated;

-- ---------- Ejemplos para ti (NO se ejecutan solos) ----------
-- Regalarte un paquete de 5:
--   select public.grant_life_scrolls((select id from auth.users where email = 'TU_CORREO@ejemplo.com'), 'quintet', 'gift');
-- Simular una compra (respeta el limite mensual de 10):
--   select public.grant_life_scrolls((select id from auth.users where email = 'TU_CORREO@ejemplo.com'), 'trio', 'purchase');
-- Ver los pergaminos de una cuenta:
--   select * from public.premium_grants where user_id = (select id from auth.users where email = 'TU_CORREO@ejemplo.com');
