-- Commit 60: usage limits for NPC conversations (the AI answers come from the npc-chat Edge Function).
-- Run ONCE in Supabase > SQL Editor. Safe to run again. Requires commit 31 (app_config).
-- The text of the conversations is NEVER stored: only "this account asked once at this time".

create table if not exists public.npc_chat_log (
  id bigint generated always as identity primary key,
  user_id uuid not null references auth.users(id) on delete cascade,
  created_at timestamptz not null default now()
);
create index if not exists npc_chat_log_user_idx on public.npc_chat_log (user_id, created_at desc);
create index if not exists npc_chat_log_time_idx on public.npc_chat_log (created_at);
alter table public.npc_chat_log enable row level security;
revoke all on public.npc_chat_log from anon, authenticated;

-- Limit for ALL players together per day (protects the free quota of the AI providers). Change it any time.
insert into public.app_config (key, value) values ('npc_global_daily', '1500')
on conflict (key) do nothing;

-- Takes one "turn" if the player is under the limits. Called by the Edge Function with the player's session.
create or replace function public.npc_chat_take()
returns jsonb
language plpgsql
security definer
set search_path to 'public'
as $$
declare
  uid uuid := auth.uid();
  hour_limit constant int := 25;   -- per player per hour
  day_limit  constant int := 80;   -- per player per day
  global_limit int := coalesce((select value::int from public.app_config where key = 'npc_global_daily'), 1500);
begin
  if uid is null then raise exception 'not logged in'; end if;

  if random() < 0.02 then
    delete from public.npc_chat_log where created_at < now() - interval '3 days';
  end if;

  if (select count(*) from public.npc_chat_log where user_id = uid and created_at > now() - interval '1 hour') >= hour_limit then
    return jsonb_build_object('ok', false, 'code', 'user_hour');
  end if;
  if (select count(*) from public.npc_chat_log where user_id = uid and created_at > now() - interval '1 day') >= day_limit then
    return jsonb_build_object('ok', false, 'code', 'user_day');
  end if;
  if (select count(*) from public.npc_chat_log where created_at > now() - interval '1 day') >= global_limit then
    return jsonb_build_object('ok', false, 'code', 'global');
  end if;

  insert into public.npc_chat_log (user_id) values (uid);
  return jsonb_build_object('ok', true, 'code', '');
end;
$$;
revoke all on function public.npc_chat_take() from public, anon;
grant execute on function public.npc_chat_take() to authenticated;

-- Change the global daily limit:  update public.app_config set value = '3000' where key = 'npc_global_daily';
-- Today's usage:                  select count(*) from public.npc_chat_log where created_at > now() - interval '1 day';
