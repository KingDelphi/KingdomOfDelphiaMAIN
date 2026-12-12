-- Commit 50: item balance. Uses the REAL type/rarity numbers of the game
-- (weapon = itemType 0; Tolyn items = rarity 7; Faith/Lucy items = rarity 10).
-- Run once; safe to repeat.
begin;

-- Faith Sword / Staff: same type+rarity as the prefabs, new stats
update public.item_catalog set stats =
 '{"weight":12,"itemType":0,"itemRarity":10,"hollyAttack":16}'::jsonb
 where item_name = 'Faith Sword';
update public.item_catalog set stats =
 '{"weight":9,"itemType":0,"itemRarity":10,"hollyAttack":10,"mana":40}'::jsonb
 where item_name = 'Faith Staff';

-- Tolyn's Dagger: drop the wrong row, update the real one
delete from public.item_catalog
 where item_name = 'Tolyn''s Dagger' and (stats->>'itemType')::int <> 0;
update public.item_catalog set stats =
 '{"weight":6,"itemType":0,"itemRarity":7,"physicalAttack":5,"criticalChance":0.05,"criticalBonus":0.1}'::jsonb
 where item_name = 'Tolyn''s Dagger';

commit;

select item_name, stats from public.item_catalog
 where item_name in ('Tolyn''s Dagger','Faith Sword','Faith Staff','Old Pendant') order by 1;
