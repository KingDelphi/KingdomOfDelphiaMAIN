-- Kingdom of Delphia - Commit 19: catalogo de items y validacion del inventario
-- Pegar TODO en Supabase > SQL Editor > New query > Run. Se puede correr mas de una vez.
-- Requiere haber corrido antes supabase_validation.sql (commit 17).
--
-- CATALOGO: items que existen en el juego. El servidor solo acepta en el inventario items que esten aqui
-- con EXACTAMENTE sus stats. Un item que no exista o con stats cambiadas se quita del guardado (se avisa en consola).
-- IMPORTANTE: cada vez que agregues un item nuevo al juego, agregalo aqui ANTES de publicarlo,
-- o los jugadores lo perderan al volver a entrar.
-- "Gold" no esta en el catalogo a proposito: el oro va al contador de oro (commit 18).

create table if not exists public.item_catalog (
  id bigint generated always as identity primary key,
  item_name text not null,
  stats jsonb not null   -- itemRarity (0 Gold,1 Common,2 Uncommon,...,7 Hero,10 Legendary), itemType (0 Weapon..9 Consumable) y stats distintos de 0
);

-- Nadie del juego lee ni escribe el catalogo; solo las funciones del servidor
alter table public.item_catalog enable row level security;
revoke all on public.item_catalog from anon, authenticated;

-- El catalogo se vuelve a cargar completo cada vez que se corre este archivo
delete from public.item_catalog;
insert into public.item_catalog (item_name, stats) values
  ('Faith Staff', '{"hollyAttack": 6, "itemRarity": 10, "itemType": 0, "mana": 20, "weight": 9.0}'::jsonb),
  ('Faith Sword', '{"hollyAttack": 10, "itemRarity": 10, "itemType": 0, "weight": 12.0}'::jsonb),
  ('Small Dagger', '{"itemRarity": 1, "itemType": 0, "physicalAttack": 2, "weight": 6.0}'::jsonb),
  ('Tolyn''s Dagger', '{"criticalBonus": 0.1, "criticalChance": 0.1, "itemRarity": 7, "itemType": 0, "physicalAttack": 7, "physicalDefense": 3, "weight": 6.0}'::jsonb),
  ('Wooden Stick', '{"itemRarity": 1, "itemType": 0, "physicalAttack": 1, "weight": 3.0}'::jsonb),
  ('Brass Shield', '{"itemRarity": 1, "itemType": 1, "physicalDefense": 2, "weight": 32.0}'::jsonb),
  ('Lucy Shield', '{"effectDuration": 1.0, "hollyDefense": 10, "hpRegen": 1, "itemRarity": 10, "itemType": 1, "physicalDefense": 10, "weight": 6.0}'::jsonb),
  ('Wooden Shield', '{"itemRarity": 1, "itemType": 1, "physicalDefense": 1, "weight": 20.0}'::jsonb),
  ('Brass Helmet', '{"itemRarity": 1, "itemType": 2, "physicalDefense": 2, "weight": 16.0}'::jsonb),
  ('Leather Helmet', '{"itemRarity": 1, "itemType": 2, "physicalDefense": 1, "weight": 12.0}'::jsonb),
  ('Tolyn''s Hat', '{"itemRarity": 7, "itemType": 2, "physicalDefense": 5, "weight": 8.0}'::jsonb),
  ('Brass Armor', '{"itemRarity": 1, "itemType": 3, "physicalDefense": 2, "weight": 99.0}'::jsonb),
  ('Leather Armor', '{"itemRarity": 1, "itemType": 3, "physicalDefense": 1, "weight": 70.0}'::jsonb),
  ('Tolyn''s Cape', '{"itemRarity": 7, "itemType": 3, "physicalDefense": 4, "weight": 2.0}'::jsonb),
  ('Brass Legs', '{"itemRarity": 1, "itemType": 4, "physicalDefense": 2, "weight": 45.0}'::jsonb),
  ('Leather Legs', '{"itemRarity": 1, "itemType": 4, "physicalDefense": 1, "weight": 22.0}'::jsonb),
  ('Leather Boots', '{"itemRarity": 1, "itemType": 5, "physicalDefense": 1, "weight": 10.0}'::jsonb),
  ('Brass Ring', '{"criticalBonus": 0.05, "criticalChance": 0.05, "itemRarity": 1, "itemType": 6, "weight": 0.1}'::jsonb),
  ('Wooden Ring', '{"criticalBonus": 0.01, "criticalChance": 0.01, "itemRarity": 1, "itemType": 6, "weight": 0.1}'::jsonb),
  ('Brass Amulet', '{"hp": 10, "itemRarity": 1, "itemType": 7, "mana": 20, "weight": 5.0}'::jsonb),
  ('Backpack', '{"itemRarity": 1, "itemType": 8, "weight": -200.0}'::jsonb),
  ('Backpack', '{"itemRarity": 1, "itemType": 8, "weight": 12.0}'::jsonb),
  ('Great Backpack', '{"itemRarity": 2, "itemType": 8, "weight": -350.0}'::jsonb),
  ('Bacon', '{"itemRarity": 1, "itemType": 9}'::jsonb),
  ('Chicken Leg', '{"itemRarity": 1, "itemType": 9}'::jsonb),
  ('Honey-Infused Bacon', '{"itemRarity": 1, "itemType": 9}'::jsonb),
  ('Pork Ham', '{"itemRarity": 1, "itemType": 9}'::jsonb),
  ('Small Health Potion', '{"effectDuration": 0.01, "hpRegen": 20, "itemRarity": 1, "itemType": 9, "weight": 0.1}'::jsonb),
  ('Small Mana Potion', '{"effectDuration": 0.01, "itemRarity": 1, "itemType": 9, "manaRegen": 20, "weight": 0.1}'::jsonb),
  ('Squash', '{"itemRarity": 1, "itemType": 9}'::jsonb);

create or replace function public.item_is_valid(it jsonb)
returns boolean
language plpgsql
stable
security definer
set search_path = public
as $$
declare
  c record;
  k text;
  ok boolean;
  q numeric;
  keys text[] := array['itemRarity','itemType','hp','mana','movementSpeed','criticalChance','criticalBonus',
                       'physicalAttack','demonAttack','hollyAttack','physicalDefense','demonDefense','hollyDefense',
                       'weight','hpRegen','manaRegen','effectDuration'];
begin
  if jsonb_typeof(it) <> 'object' then
    return false;
  end if;

  q := coalesce((it ->> 'quantity')::numeric, 0);
  if q < 0 or q > 999 then
    return false;
  end if;

  for c in select stats from public.item_catalog where item_name = it ->> 'itemName' loop
    ok := true;
    foreach k in array keys loop
      if abs(coalesce((it ->> k)::numeric, 0) - coalesce((c.stats ->> k)::numeric, 0)) > 0.001 then
        ok := false;
        exit;
      end if;
    end loop;
    if ok then
      return true;
    end if;
  end loop;

  return false;
exception when others then
  return false;
end;
$$;

revoke all on function public.item_is_valid(jsonb) from public;

-- Funcion de guardado completa (reemplaza la del commit 17, ahora tambien valida items)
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
                dropped := array[]::text[];
                for it in select value from jsonb_array_elements(coalesce(j -> 'inventoryItems', '[]'::jsonb)) loop
                  if public.item_is_valid(it) then
                    clean := clean || jsonb_build_array(it);
                    total := total + greatest(coalesce((it ->> 'quantity')::bigint, 0), 1);
                  else
                    dropped := dropped || coalesce(it ->> 'itemName', '?');
                  end if;
                end loop;

                old_total := 0;
                if has_old then
                  select coalesce(sum(greatest(coalesce((x ->> 'quantity')::bigint, 0), 1)), 0) into old_total
                    from jsonb_array_elements(coalesce(prev.value::jsonb -> 'inventoryItems', '[]'::jsonb)) x;
                end if;
                item_peak := greatest(old_total, coalesce((new_meta ->> 'item_peak')::bigint, 0));
                item_credit := least(item_cap, coalesce((new_meta ->> 'item_credit')::numeric, item_cap) + item_rate * mins);

                -- Recuperar items (bolsa de muerte) hasta la cantidad maxima que ya tuvo es valido
                if total > old_total and total - old_total > item_credit and total > item_peak then
                  reason := 'items gained too fast';
                else
                  new_meta := jsonb_set(new_meta, '{item_credit}', to_jsonb(greatest(item_credit - greatest(total - old_total, 0), 0)));
                  new_meta := jsonb_set(new_meta, '{item_peak}', to_jsonb(greatest(item_peak, total)));
                  -- Se guarda el inventario ya limpio (sin items que no existen o con stats cambiadas)
                  v := jsonb_set(j, '{inventoryItems}', clean)::text;
                  if coalesce(array_length(dropped, 1), 0) > 0 then
                    warnings := warnings || jsonb_build_object('key', k,
                      'reason', 'removed unknown or altered items: ' || array_to_string(dropped, ', '));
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
