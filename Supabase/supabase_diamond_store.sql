-- Kingdom of Delphia - Commit 29: mochilas de la tienda de paga (por cuenta)
-- Pegar TODO en Supabase > SQL Editor > New query > Run. Se puede correr mas de una vez.
-- Requiere haber corrido antes los SQL de los commits 14-25.
--
-- Las mochilas de paga se compran UNA vez por cuenta y se pueden equipar en cualquier heroe.
--   Traveler's Backpack (+1600 Capacity, $1.99) | Explorer's Backpack (+2600, $3.99) | Hoarder's Backpack (+4500, $6.99)
-- Quien las entrega: SOLO tu, desde el SQL Editor (y mas adelante el pago verificado). Ejemplo al final del archivo.
-- Al guardar, el servidor quita del inventario cualquier mochila de paga que la cuenta no haya comprado.

-- 1) Compras
create table if not exists public.account_backpacks (
  id bigint generated always as identity primary key,
  user_id uuid not null references auth.users(id) on delete cascade,
  backpack text not null,
  source text not null default 'manual',
  granted_at timestamptz not null default now(),
  unique (user_id, backpack)
);
alter table public.account_backpacks enable row level security;
revoke all on public.account_backpacks from anon, authenticated;
grant select on public.account_backpacks to authenticated;
drop policy if exists "account_backpacks select own" on public.account_backpacks;
create policy "account_backpacks select own" on public.account_backpacks for select to authenticated using (user_id = auth.uid());

-- 2) Catalogo: las 3 mochilas existen como item (el peso negativo es solo su identidad; la Capacity sale de backpack_bonus)
insert into public.item_catalog (item_name, stats)
select v.n, v.s::jsonb from (values
  ('Traveler''s Backpack', '{"itemRarity": 2, "itemType": 8, "weight": -1600.0}'),
  ('Explorer''s Backpack', '{"itemRarity": 3, "itemType": 8, "weight": -2600.0}'),
  ('Hoarder''s Backpack',  '{"itemRarity": 4, "itemType": 8, "weight": -4500.0}')
) as v(n, s)
where not exists (select 1 from public.item_catalog c where c.item_name = v.n);

-- 3) Entregar una mochila (solo desde el SQL Editor)
create or replace function public.grant_backpack(p_user_id uuid, p_backpack text, p_source text default 'manual')
returns void
language plpgsql
security definer
set search_path = public
as $$
begin
  if p_backpack not in ('Traveler''s Backpack', 'Explorer''s Backpack', 'Hoarder''s Backpack') then
    raise exception 'unknown backpack: %', p_backpack;
  end if;
  insert into public.account_backpacks (user_id, backpack, source) values (p_user_id, p_backpack, coalesce(p_source, 'manual'))
  on conflict (user_id, backpack) do nothing;
end;
$$;
revoke all on function public.grant_backpack(uuid, text, text) from public, anon, authenticated;

-- 4) Que mochilas tengo (la tienda del juego lo lee)
create or replace function public.my_backpacks()
returns jsonb
language sql
stable
security definer
set search_path = public
as $$
  select jsonb_build_object('items', coalesce(jsonb_agg(backpack order by backpack), '[]'::jsonb))
  from public.account_backpacks where user_id = auth.uid();
$$;
revoke all on function public.my_backpacks() from public;
grant execute on function public.my_backpacks() to authenticated;

-- 5) Regla de propiedad: una mochila de paga solo es valida si la cuenta la compro
create or replace function public.backpack_owned(p_user uuid, p_name text)
returns boolean
language sql
stable
security definer
set search_path = public
as $$
  select case
    when p_name in ('Traveler''s Backpack', 'Explorer''s Backpack', 'Hoarder''s Backpack')
      then exists (select 1 from public.account_backpacks where user_id = p_user and backpack = p_name)
    else true
  end;
$$;
revoke all on function public.backpack_owned(uuid, text) from public;

-- 6) Funcion de guardado (la del commit 25 + la regla de propiedad)
create or replace function public.save_player_data(p_rows jsonb)
returns jsonb
language plpgsql
security definer
set search_path = public
as $$
declare
  uid uuid := auth.uid();
  xp_rate constant numeric := 3600;
  xp_cap constant numeric := 3000;
  gold_rate constant numeric := 1700;
  gold_cap constant numeric := 8000;
  item_rate constant numeric := 300;   -- items por minuto (mobs sueltan hasta ~4 items; un mob por segundo)
  item_cap constant numeric := 400;    -- margen maximo (el regalo del Tio Juancho son ~30)
  unlock_level constant int := 10;   -- nivel que un heroe basico necesita para desbloquear al siguiente

  r jsonb;
  k text;
  kd text;
  v text;
  prev public.player_data%rowtype;
  has_old boolean;
  reason text;
  new_meta jsonb;
  mins numeric;
  saved int := 0;
  warnings jsonb := '[]'::jsonb;
  rejected jsonb := '[]'::jsonb;

  j jsonb;
  oj jsonb;
  lvl int; lvl_xp int; hi int; old_hi int;
  t_new numeric; t_old numeric; credit numeric;
  g bigint; og bigint; peak bigint;
  it jsonb; clean jsonb; dropped text[]; total bigint; old_total bigint; item_peak bigint; item_credit numeric;
  names text[]; old_names text[]; n text; unlocker text; pv text; need_hi int;
  -- Peso (Capacity)
  w_rate constant numeric := 900;      -- peso que se puede ganar por minuto (un mob suelta ~6; 60 mobs/min = ~360)
  w_cap constant numeric := 2500;      -- margen maximo (el regalo del Tio Juancho pesa ~139)
  hp_allow constant numeric := 3000;   -- HP maximo que se asume posible (el servidor no conoce el HP real)
  carry_load numeric; old_load numeric; best_bonus numeric; w_peak numeric; w_credit numeric; cap_max numeric;
begin
  if uid is null then
    raise exception 'not authenticated';
  end if;
  if p_rows is null or jsonb_typeof(p_rows) <> 'array' or jsonb_array_length(p_rows) > 100 then
    raise exception 'bad request';
  end if;

  -- Pasada 1: todo menos desbloqueos. Pasada 2: desbloqueos (ya con el progreso de este mismo lote guardado)
  for pass in 1 .. 2 loop
    for r in select value from jsonb_array_elements(p_rows) loop
      k := r ->> 'key';
      kd := r ->> 'kind';
      v := r ->> 'value';

      if k is not null and starts_with(k, 'HeroUnlocked_') <> (pass = 2) then
        continue;
      end if;
      if k is null and pass = 2 then
        continue;
      end if;

      reason := null;

      -- ---------- formato ----------
      if k is null or char_length(k) not between 1 and 200 or k ~ '[[:cntrl:]]' then
        reason := 'invalid key';
      elsif kd is null or kd not in ('s', 'i') then
        reason := 'invalid kind';
      elsif v is null or char_length(v) > 200000 then
        reason := 'invalid value';
      elsif kd = 'i' and v !~ '^-?[0-9]{1,9}$' then
        reason := 'invalid number';
      end if;

      has_old := false;
      new_meta := '{}'::jsonb;
      mins := 0;

      if reason is null then
        select * into prev from public.player_data where user_id = uid and key = k;
        has_old := found;
        if has_old then
          new_meta := prev.meta;
          -- Solo cuenta el tiempo desde el ultimo guardado, maximo 10 minutos
          mins := least(greatest(extract(epoch from (now() - prev.updated_at)) / 60.0, 0), 10);
        elsif (select count(*) from public.player_data where user_id = uid) >= 2000 then
          reason := 'too many entries';
        end if;
      end if;

      -- ---------- reglas por tipo de dato ----------
      if reason is null then
        begin
          if starts_with(k, 'HeroDead_') then
            -- Un heroe muerto no revive por guardado. (Revivir sera con items, en un commit futuro.)
            if kd <> 'i' or v::int <> 1 then
              reason := 'permadeath cannot be undone';
            end if;

          elsif starts_with(k, 'HeroProgress_') then
            j := v::jsonb;
            lvl := (j ->> 'level')::int;
            lvl_xp := coalesce((j ->> 'levelExperience')::int, 0);
            hi := coalesce((j ->> 'highestLevel')::int, lvl);

            if lvl < 1 or lvl > 99 or hi < lvl or hi > 99 then
              reason := 'level out of range';
            else
              t_new := public.xp_total(lvl, lvl_xp);
              if has_old then
                oj := prev.value::jsonb;
                t_old := public.xp_total((oj ->> 'level')::int, coalesce((oj ->> 'levelExperience')::int, 0));
                old_hi := coalesce((oj ->> 'highestLevel')::int, (oj ->> 'level')::int);
              else
                t_old := 0;
                old_hi := 1;
              end if;

              credit := least(xp_cap, coalesce((new_meta ->> 'xp_credit')::numeric, xp_cap) + xp_rate * mins);

              if hi < old_hi then
                reason := 'highest level cannot go down';
              elsif hi > greatest(old_hi, lvl) then
                reason := 'highest level does not match level';
              elsif t_new - t_old > credit then
                reason := 'experience gain too fast';
              else
                new_meta := jsonb_set(new_meta, '{xp_credit}', to_jsonb(credit - greatest(t_new - t_old, 0)));
              end if;
            end if;

          elsif starts_with(k, 'PlayerInventory_') then
            j := v::jsonb;
            g := (j ->> 'gold')::bigint;

            if g < 0 or g > 100000000 then
              reason := 'gold out of range';
            elsif jsonb_array_length(coalesce(j -> 'inventoryItems', '[]'::jsonb)) > 1000 then
              reason := 'too many items';
            else
              og := 0;
              if has_old then
                og := coalesce((prev.value::jsonb ->> 'gold')::bigint, 0);
              end if;
              peak := greatest(og, coalesce((new_meta ->> 'gold_peak')::bigint, 0));
              credit := least(gold_cap, coalesce((new_meta ->> 'gold_credit')::numeric, gold_cap) + gold_rate * mins);

              -- Recuperar oro (por ejemplo de una bolsa de muerte) hasta el maximo que ya tuvo es valido
              if g > og and g - og > credit and g > peak then
                reason := 'gold gain too fast';
              else
                new_meta := jsonb_set(new_meta, '{gold_credit}', to_jsonb(greatest(credit - greatest(g - og, 0), 0)));
                new_meta := jsonb_set(new_meta, '{gold_peak}', to_jsonb(greatest(peak, g)));
              end if;

              -- ---------- items del inventario: deben existir en item_catalog con sus stats ----------
              if reason is null then
                if jsonb_array_length(coalesce(j -> 'equippedItems', '[]'::jsonb)) > 20 then
                  reason := 'too many equipped items';
                end if;
              end if;

              if reason is null then
                clean := '[]'::jsonb;
                total := 0;
                carry_load := 0;
                best_bonus := 0;
                dropped := array[]::text[];
                for it in select value from jsonb_array_elements(coalesce(j -> 'inventoryItems', '[]'::jsonb)) loop
                  if public.item_is_valid(it) and public.backpack_owned(uid, it ->> 'itemName') then
                    clean := clean || jsonb_build_array(it);
                    total := total + greatest(coalesce((it ->> 'quantity')::bigint, 0), 1);
                    if coalesce((it ->> 'itemType')::int, -1) = 8 then
                      best_bonus := greatest(best_bonus, public.backpack_bonus(it ->> 'itemName'));
                    elsif coalesce((it ->> 'weight')::numeric, 0) > 0 then
                      carry_load := carry_load + (it ->> 'weight')::numeric * greatest(coalesce((it ->> 'quantity')::numeric, 0), 1);
                    end if;
                  else
                    dropped := dropped || coalesce(it ->> 'itemName', '?');
                  end if;
                end loop;

                old_total := 0;
                if has_old then
                  select coalesce(sum(greatest(coalesce((x ->> 'quantity')::bigint, 0), 1)), 0) into old_total
                    from jsonb_array_elements(coalesce(prev.value::jsonb -> 'inventoryItems', '[]'::jsonb)) x;
                end if;
                old_load := 0;
                if has_old then
                  select coalesce(sum((x ->> 'weight')::numeric * greatest(coalesce((x ->> 'quantity')::numeric, 0), 1)), 0) into old_load
                    from jsonb_array_elements(coalesce(prev.value::jsonb -> 'inventoryItems', '[]'::jsonb)) x
                   where coalesce((x ->> 'itemType')::int, -1) <> 8 and coalesce((x ->> 'weight')::numeric, 0) > 0;
                end if;
                w_peak := greatest(old_load, coalesce((new_meta ->> 'weight_peak')::numeric, 0));
                w_credit := least(w_cap, coalesce((new_meta ->> 'weight_credit')::numeric, w_cap) + w_rate * mins);
                cap_max := 150 + hp_allow * 0.5 + best_bonus;

                item_peak := greatest(old_total, coalesce((new_meta ->> 'item_peak')::bigint, 0));
                item_credit := least(item_cap, coalesce((new_meta ->> 'item_credit')::numeric, item_cap) + item_rate * mins);

                -- Recuperar items (bolsa de muerte) hasta la cantidad maxima que ya tuvo es valido
                if carry_load > cap_max * 1.1 then
                  reason := 'carry weight too high';
                elsif carry_load > old_load and carry_load - old_load > w_credit and carry_load > w_peak then
                  reason := 'weight gained too fast';
                elsif total > old_total and total - old_total > item_credit and total > item_peak then
                  reason := 'items gained too fast';
                else
                  new_meta := jsonb_set(new_meta, '{weight_credit}', to_jsonb(greatest(w_credit - greatest(carry_load - old_load, 0), 0)));
                  new_meta := jsonb_set(new_meta, '{weight_peak}', to_jsonb(greatest(w_peak, carry_load)));
                  new_meta := jsonb_set(new_meta, '{item_credit}', to_jsonb(greatest(item_credit - greatest(total - old_total, 0), 0)));
                  new_meta := jsonb_set(new_meta, '{item_peak}', to_jsonb(greatest(item_peak, total)));
                  -- Se guarda el inventario ya limpio (sin items que no existen o con stats cambiadas)
                  v := jsonb_set(j, '{inventoryItems}', clean)::text;
                  if coalesce(array_length(dropped, 1), 0) > 0 then
                    warnings := warnings || jsonb_build_object('key', k,
                      'reason', 'removed unknown, altered or not-owned items: ' || array_to_string(dropped, ', '));
                  end if;
                end if;
              end if;
            end if;

          elsif starts_with(k, 'HeroUnlocked_') then
            names := coalesce(string_to_array(nullif(v, ''), '|'), array[]::text[]);

            if has_old then
              old_names := coalesce(string_to_array(nullif(prev.value, ''), '|'), array[]::text[]);
              foreach n in array old_names loop
                if not (n = any(names)) then
                  reason := 'unlocks cannot be removed';
                end if;
              end loop;
            end if;

            if reason is null then
              foreach n in array names loop
                if n in ('Tres Deseos', 'Esqueletico', 'Lobin', 'La Momia Verdulera', 'Cerebrito') then
                  continue; -- iniciadores
                end if;

                -- Para agregar un heroe nuevo (por ejemplo Rimbombante) hay que agregar su linea aqui
                unlocker := case n
                  when 'El Clerigo de la Cruz' then 'Cerebrito'
                  when 'El Soldado Bigotes' then 'Esqueletico'
                  when 'El Guardia de Acero' then 'Lobin'
                  when 'El Ninja de la Oscuridad' then 'La Momia Verdulera'
                  else null
                end;

                if unlocker is null then
                  reason := 'unknown hero: ' || n;
                else
                  select value into pv from public.player_data
                   where user_id = uid and key = 'HeroProgress_' || substr(k, 14) || '_' || unlocker;
                  need_hi := 0;
                  if pv is not null then
                    need_hi := greatest(coalesce((pv::jsonb ->> 'highestLevel')::int, 0), coalesce((pv::jsonb ->> 'level')::int, 0));
                  end if;
                  if need_hi < unlock_level then
                    reason := 'hero not unlocked yet: ' || n;
                  end if;
                end if;
              end loop;
            end if;

          elsif starts_with(k, 'HeroTavern_') or starts_with(k, 'SavedSceneIndex_') then
            if kd <> 'i' or v::int < 0 or v::int > 500 then
              reason := 'invalid scene';
            end if;
          end if;
        exception when others then
          reason := 'invalid data';
        end;
      end if;

      -- ---------- guardar o rechazar ----------
      if reason is null then
        insert into public.player_data (user_id, key, kind, value, meta)
        values (uid, k, kd, v, new_meta)
        on conflict (user_id, key)
        do update set kind = excluded.kind, value = excluded.value, meta = excluded.meta;
        saved := saved + 1;
      else
        rejected := rejected || jsonb_build_object('key', coalesce(k, ''), 'reason', reason);
      end if;
    end loop;
  end loop;

  return jsonb_build_object('saved', saved, 'rejected', rejected, 'warnings', warnings);
end;
$$;

revoke all on function public.save_player_data(jsonb) from public;
grant execute on function public.save_player_data(jsonb) to authenticated;


-- ---------------------------------------------------------------
-- EJEMPLO para darte una mochila a ti (cambia el correo y quita los guiones del inicio):
-- select public.grant_backpack((select id from auth.users where email = 'tu@correo.com'), 'Traveler''s Backpack');
-- Comprobar: select * from public.account_backpacks;
