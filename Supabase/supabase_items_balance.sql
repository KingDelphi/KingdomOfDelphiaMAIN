-- Commit 50: item balance + Old Pendant in item_catalog.
-- Safe to run more than once. It ONLY ADDS rows (old rows are kept so heroes
-- that already own the old versions do not lose them on the next save).
-- item_is_valid() accepts an item if ANY row of that name matches its stats;
-- missing keys count as 0.
-- itemRarity: Epic=8, SemiRare=3, Dreamer=11.  itemType: Weapon=4, Amulet=7.

with new_items(item_name, stats) as (
  values
  ('Tolyn''s Dagger', '{"itemRarity":8,"itemType":4,"physicalAttack":5,"criticalChance":0.05,"criticalBonus":0.10,"weight":6}'::jsonb),
  ('Old Pendant',     '{"itemRarity":3,"itemType":7,"hp":25,"mana":25,"weight":4}'::jsonb),
  ('Faith Sword',     '{"itemRarity":11,"itemType":4,"hollyAttack":16,"weight":12}'::jsonb),
  ('Faith Staff',     '{"itemRarity":11,"itemType":4,"hollyAttack":10,"mana":40,"weight":9}'::jsonb)
)
insert into public.item_catalog (item_name, stats)
select n.item_name, n.stats
from new_items n
where not exists (
  select 1 from public.item_catalog c
  where c.item_name = n.item_name and c.stats = n.stats
);

-- Check:
select item_name, stats from public.item_catalog
where item_name in ('Tolyn''s Dagger','Old Pendant','Faith Sword','Faith Staff')
order by 1;

-- LATER (after the beta heroes no longer carry old versions), optional cleanup
-- of the old Dagger / Faith rows. Do NOT run it now.
