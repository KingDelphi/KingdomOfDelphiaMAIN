-- Commit 56: the server decides quest rewards and remembers every claim.
-- Run ONCE in Supabase > SQL Editor. Safe to run again (it updates the catalog).
-- What it stops: claiming the same quest again (even after editing the local save),
-- claiming out of order, changing the reward amounts, and claiming many quests in seconds.
-- What it cannot check: whether the objectives (kills, items) were really done.

create table if not exists public.quest_catalog (
  quest_id text primary key,
  prereq text references public.quest_catalog(quest_id),
  xp int not null default 0,
  gold int not null default 0,
  item text,
  min_gap_seconds int not null default 20
);

create table if not exists public.quest_claims (
  user_id uuid not null references auth.users(id) on delete cascade,
  server text not null,
  hero text not null,
  quest_id text not null references public.quest_catalog(quest_id),
  claimed_at timestamptz not null default now(),
  primary key (user_id, server, hero, quest_id)
);

alter table public.quest_catalog enable row level security;
alter table public.quest_claims enable row level security;
revoke all on public.quest_catalog from anon, authenticated;
revoke all on public.quest_claims from anon, authenticated;

-- Rewards (edit here, not in the game). tio2 has no prerequisite so heroes that
-- already finished tio1 before this update are not blocked.
insert into public.quest_catalog (quest_id, prereq, xp, gold, item) values
  ('tio1',           null,         300,  500, null),
  ('tio2',           null,         750, 1000, 'Old Pendant'),
  ('alianza1',       null,         400,  600, null),
  ('alianza2',       'alianza1',   900, 1500, null),
  ('alianza3',       'alianza2',  1500, 2500, null),
  ('coleccionista1', null,         500,  800, null),
  ('rey1',           null,         600, 1000, null),
  ('delphium1',      null,         600, 1000, null),
  ('jurgentzu1',     null,        2000, 3000, null)
on conflict (quest_id) do update
  set prereq = excluded.prereq, xp = excluded.xp, gold = excluded.gold, item = excluded.item;

create or replace function public.claim_quest(p_server text, p_hero text, p_quest text)
returns jsonb
language plpgsql
security definer
set search_path to 'public'
as $$
declare
  uid uuid := auth.uid();
  c public.quest_catalog%rowtype;
  sv text := btrim(coalesce(p_server, ''));
  hr text := btrim(coalesce(p_hero, ''));
  last_claim timestamptz;
begin
  if uid is null then raise exception 'not logged in'; end if;
  if char_length(sv) not between 1 and 60 or char_length(hr) not between 1 and 60 then
    raise exception 'invalid request';
  end if;

  select * into c from public.quest_catalog where quest_id = p_quest;
  if not found then raise exception 'unknown quest'; end if;

  -- already claimed: no reward again
  if exists (select 1 from public.quest_claims
             where user_id = uid and server = sv and hero = hr and quest_id = c.quest_id) then
    return jsonb_build_object('ok', true, 'already', true, 'xp', 0, 'gold', 0, 'item', null);
  end if;

  if c.prereq is not null and not exists (select 1 from public.quest_claims
      where user_id = uid and server = sv and hero = hr and quest_id = c.prereq) then
    raise exception 'prerequisite missing';
  end if;

  select max(claimed_at) into last_claim from public.quest_claims
   where user_id = uid and server = sv and hero = hr;
  if last_claim is not null and last_claim > now() - make_interval(secs => c.min_gap_seconds) then
    raise exception 'too fast';
  end if;

  insert into public.quest_claims (user_id, server, hero, quest_id) values (uid, sv, hr, c.quest_id);

  return jsonb_build_object('ok', true, 'already', false, 'xp', c.xp, 'gold', c.gold, 'item', c.item);
end;
$$;

revoke all on function public.claim_quest(text, text, text) from public, anon;
grant execute on function public.claim_quest(text, text, text) to authenticated;

-- For tests only: let a hero claim a quest again (replace the values).
-- delete from public.quest_claims where hero = 'Esqueletico' and quest_id = 'alianza1';
