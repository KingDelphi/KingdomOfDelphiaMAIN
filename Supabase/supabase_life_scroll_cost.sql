-- Kingdom of Delphia - Commit 33: costo del Life Scroll segun el heroe + limite de 20 al mes
-- Pegar TODO en Supabase > SQL Editor > New query > Run. Se puede correr mas de una vez.
-- Requiere el SQL del commit 20 (Life Scroll).
--
-- REGLAS:
--   * Costo de revivir: de 1 pergamino (heroe mas debil) a 10 (el mas fuerte), segun el orden de debilidad a fuerza.
--     Se puede cambiar un heroe: update public.hero_revive_cost set cost = 4 where hero = 'Lobin';
--   * Si no alcanzan los pergaminos NO se gasta ninguno. Se gastan primero los que vencen antes.
--   * Limite de COMPRA: 20 pergaminos por mes (UTC). Paquetes: single 1, trio 3, quintet 5, ten 10, twenty 20.

create table if not exists public.hero_revive_cost (
  hero text primary key,
  cost int not null check (cost between 1 and 20)
);
alter table public.hero_revive_cost enable row level security;
revoke all on public.hero_revive_cost from anon, authenticated;

insert into public.hero_revive_cost (hero, cost) values
  ('Cerebrito', 1),
  ('Esqueletico', 1),
  ('Lobin', 1),
  ('La Momia Verdulera', 1),
  ('Pium Pium', 1),
  ('El Soldadito Mojoncio', 1),
  ('El Soldado del Futuro', 1),
  ('Metamami', 1),
  ('The Cop', 1),
  ('El Ninja de la Oscuridad', 1),
  ('El Soldado Bigotes', 1),
  ('El Clerigo de la Cruz', 1),
  ('El Guardia de Acero', 1),
  ('Tres Deseos', 1),
  ('La Flecha Helada', 2),
  ('La Lumbre', 2),
  ('La Flecha Esmeralda', 2),
  ('El Pinshi Indio', 2),
  ('El Tronco Verde', 2),
  ('El Druida de la Tierra', 2),
  ('El Mago de Agua', 2),
  ('El Mago de Fuego', 2),
  ('El Hechicero de Hielo', 2),
  ('El Hechicero de la Naturaleza', 2),
  ('El Hechicero de Luz', 2),
  ('El Capitan Zoom Zoom', 2),
  ('Rebeca, la Heroina', 2),
  ('Chiquitiboom Bombita', 2),
  ('El General Calavera', 3),
  ('El General Comando', 3),
  ('Guardia de la Noche', 3),
  ('Miguel, el Rey Magico', 3),
  ('El Caballero de la Cruz', 3),
  ('El Caballero Carmin', 3),
  ('El Faraon Escarabajo', 3),
  ('Estrellita Boom Boom', 3),
  ('Rimbombante', 3),
  ('Rakata', 3),
  ('Paka Pum Pim', 3),
  ('El Patriota', 3),
  ('El Samurai Rojo', 3),
  ('Mushogun, el Samurai Demonio', 4),
  ('La Reina Floripondia', 4),
  ('General Arturus', 4),
  ('Lola, la Coneja', 4),
  ('La Princesa Mocosa', 4),
  ('El Verdugo del Infierno', 4),
  ('El Demonio Purpura', 4),
  ('Chistosito', 4),
  ('Bomboncito', 4),
  ('Gaia, el Caballero Feroz', 4),
  ('El Rey Cielo', 4),
  ('El Guerrero de los Ojos Rojos', 4),
  ('El Guerrero del Fuego Purpura', 4),
  ('El Guerrero de la Luna Roja', 4),
  ('El Rey Fantasma', 5),
  ('El Rey Calavera', 5),
  ('El Faraon Perro', 5),
  ('Tutankabron', 5),
  ('Lowsty, el Laser', 5),
  ('Giovanni, el Ojo Rojo', 5),
  ('Espopotanjam', 5),
  ('El Silenciador', 5),
  ('Parangaricutirimicuaro', 5),
  ('Menganito', 5),
  ('Zutanito', 5),
  ('Fulanito', 5),
  ('Elsa Yayin', 5),
  ('Chiquilin', 6),
  ('Aguijon del Desierto', 6),
  ('Tolyn, la Pluma', 6),
  ('El Inquisidor', 6),
  ('El Tremendo Capitan Jurgensito', 6),
  ('Dieguito, el Payasito', 6),
  ('El Dieguito', 6),
  ('Jessica, la Moñuda', 6),
  ('La Reina Adriana', 6),
  ('Diego, el Rey Destructor', 6),
  ('Nekril, el Amigo del Conocido', 6),
  ('Jurgentzu, el Noble', 6),
  ('Emeth, el Duende Travieso', 6),
  ('El Rey Jurgentzu', 6),
  ('Sinkia, el Monstruo de Luz', 7),
  ('El Diego', 7),
  ('Jurgentzu, el Leon de Fuego', 7),
  ('Gerardo, el Rey Dinosaurio', 7),
  ('Delphi, Guardian Universal', 7),
  ('Gerardo, el Angel Guardian', 7),
  ('Delphi, Valkyria Fantasma', 7),
  ('Delphi, el Mitologico', 7),
  ('Jurgensaurio, el Dragon Indomable', 7),
  ('Miriam Delphos', 7),
  ('Delphi, el Supremo', 7),
  ('Haken Inferno, el Apocaliptico', 7),
  ('Delphi, el Rey de los Mundos', 7),
  ('Martina Delphos', 8),
  ('Delphi, Rey del Tiempo', 8),
  ('Chispitas', 8),
  ('Delphi, el Metamago Creador de Mundos', 8),
  ('Delphina, la Emperatriz Fenix', 8),
  ('Delphita, la Pinga', 8),
  ('Luis, el Angel 666', 8),
  ('Tao, el Generalissimo Delphi', 8),
  ('Rayfusha, el Caballero de las Gemas', 8),
  ('Delphi, el Liberador', 8),
  ('Darth Ante, el Caballero Dorado', 8),
  ('Delphi, Rey de Delphia', 8),
  ('Delphitzu, el Amo de las Travesuras', 8),
  ('El Destroyer', 8),
  ('Alianza Delphi', 9),
  ('Delphi, el Fascinante', 9),
  ('Delphi, el Magnifico', 9),
  ('Delphi, el Magnanimo', 9),
  ('Delphi, la Bestia Dorada', 9),
  ('La Quimera Delphi', 9),
  ('Delphi, el Coleccionista de Memorias', 9),
  ('Delphi, el Rey de los Dioses', 9),
  ('Delphi Arceo', 9),
  ('Delphito, el Bebito', 9),
  ('Delphito, el Bonito', 9),
  ('Delphi, el Infinito', 9),
  ('Jurgentzu, Rey Hades', 9),
  ('Delphium, el Creador del Tiempo', 10)
on conflict (hero) do update set cost = excluded.cost;

create or replace function public.revive_cost(p_hero text)
returns int
language sql
stable
security definer
set search_path = public
as $$
  select cost from public.hero_revive_cost where hero = p_hero;
$$;
revoke all on function public.revive_cost(text) from public;
grant execute on function public.revive_cost(text) to authenticated;

-- Entregar pergaminos (limite mensual 20, paquetes nuevos)
create or replace function public.grant_life_scrolls(p_user uuid, p_pack text, p_source text default 'admin', p_quantity int default null)
returns int
language plpgsql
security definer
set search_path = public
as $$
declare
  qty int;
  bought int;
  month_cap constant int := 20;
begin
  qty := case p_pack when 'single' then 1 when 'trio' then 3 when 'quintet' then 5 when 'ten' then 10 when 'twenty' then 20 when 'custom' then p_quantity else null end;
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

-- Revivar: gasta "cost" pergaminos (todo o nada)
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
  need int;
  have int;
  g record;
  take int;
  pv jsonb;
  lvl int;
  left_scrolls int;
begin
  if uid is null then
    raise exception 'not authenticated';
  end if;
  if p_server is null or p_hero is null or char_length(p_server) > 100 or char_length(p_hero) > 100
     or p_server ~ '[[:cntrl:]]' or p_hero ~ '[[:cntrl:]]' then
    raise exception 'invalid request';
  end if;

  select cost into need from public.hero_revive_cost where hero = p_hero;
  if need is null then
    raise exception 'invalid hero';
  end if;

  select username into uname from public.profiles where user_id = uid;
  if uname is null then
    raise exception 'no profile';
  end if;

  dead_key := 'HeroDead_' || p_server || '_' || uname || '_' || p_hero;
  perform 1 from public.player_data where user_id = uid and key = dead_key for update;
  if not found then
    raise exception 'hero is not dead';
  end if;

  -- Bloquear los paquetes y comprobar que alcanzan
  select coalesce(sum(remaining), 0) into have from (
    select remaining from public.premium_grants
     where user_id = uid and item = 'life_scroll' and remaining > 0 and expires_at > now()
     for update) s;
  if have < need then
    raise exception 'not enough life scrolls: need %', need;
  end if;

  -- Gastar primero los que vencen antes
  for g in select id, remaining from public.premium_grants
            where user_id = uid and item = 'life_scroll' and remaining > 0 and expires_at > now()
            order by expires_at, id
  loop
    exit when need <= 0;
    take := least(g.remaining, need);
    update public.premium_grants set remaining = remaining - take where id = g.id;
    need := need - take;
  end loop;

  delete from public.player_data where user_id = uid and key = dead_key;

  prog_key := 'HeroProgress_' || p_server || '_' || uname || '_' || p_hero;
  select value::jsonb into pv from public.player_data where user_id = uid and key = prog_key;
  lvl := null;
  if pv is not null then
    lvl := coalesce((pv ->> 'level')::int, 1);
  end if;

  insert into public.scroll_uses (user_id, server, hero, old_level, new_level)
  values (uid, p_server, p_hero, lvl, lvl);

  select coalesce(sum(remaining), 0)::int into left_scrolls
    from public.premium_grants
   where user_id = uid and item = 'life_scroll' and expires_at > now();

  return jsonb_build_object('ok', true, 'hero', p_hero, 'old_level', lvl, 'new_level', lvl, 'scrolls_left', left_scrolls);
end;
$$;
revoke all on function public.use_life_scroll(text, text) from public;
grant execute on function public.use_life_scroll(text, text) to authenticated;
