-- Commit 57: chat moderation tools for the administrator (you).
-- Run ONCE in Supabase > SQL Editor. Safe to run again.
-- Requires commit 37 (admin_actions, admin_ban) and commit 55 (chat_reports).
-- Only you can call the admin_* functions from the SQL editor. Players can only read their own chat status.

create table if not exists public.chat_mutes (
  user_id uuid primary key references auth.users(id) on delete cascade,
  until timestamptz,            -- null = permanent
  reason text,
  created_at timestamptz not null default now()
);
alter table public.chat_mutes enable row level security;
revoke all on public.chat_mutes from anon, authenticated;

alter table public.chat_reports add column if not exists note text;

-- The player asks if he is muted (the game checks this on entering and every 5 minutes)
create or replace function public.my_chat_status()
returns jsonb
language plpgsql
stable
security definer
set search_path to 'public'
as $$
declare uid uuid := auth.uid(); m public.chat_mutes%rowtype;
begin
  if uid is null then raise exception 'not logged in'; end if;
  select * into m from public.chat_mutes where user_id = uid;
  if found and (m.until is null or m.until > now()) then
    return jsonb_build_object('muted', true, 'until', m.until, 'reason', coalesce(m.reason, ''));
  end if;
  return jsonb_build_object('muted', false, 'until', null, 'reason', '');
end;
$$;
revoke all on function public.my_chat_status() from public, anon;
grant execute on function public.my_chat_status() to authenticated;

-- Reports to review (newest first). Shows how many different people reported the same name in 7 days.
create or replace function public.admin_chat_reports(p_status text default 'open', p_limit int default 30)
returns table (id bigint, created_at timestamptz, reporter_name text, reported_name text,
               reporter_count_7d bigint, reason text, evidence jsonb, status text, reported_email text)
language sql
stable
security definer
set search_path to 'public'
as $$
  select r.id, r.created_at, r.reporter_name, r.reported_name,
         (select count(distinct r2.reporter_id) from public.chat_reports r2
           where lower(r2.reported_name) = lower(r.reported_name) and r2.created_at > now() - interval '7 days'),
         r.reason, r.evidence, r.status,
         (select u.email from auth.users u join public.profiles p on p.user_id = u.id
           where lower(p.username) = lower(r.reported_name) limit 1)
  from public.chat_reports r
  where p_status = 'all' or r.status = p_status
  order by r.created_at desc
  limit least(greatest(p_limit, 1), 200);
$$;
revoke all on function public.admin_chat_reports(text, int) from public, anon, authenticated;

-- Close a report: status = reviewed | actioned | dismissed
create or replace function public.admin_resolve_report(p_id bigint, p_status text, p_note text default null)
returns void
language plpgsql
security definer
set search_path to 'public'
as $$
begin
  if p_status not in ('reviewed', 'actioned', 'dismissed') then raise exception 'invalid status'; end if;
  update public.chat_reports set status = p_status, note = p_note where id = p_id;
end;
$$;
revoke all on function public.admin_resolve_report(bigint, text, text) from public, anon, authenticated;

-- Mute an account from chat. p_hours = null -> permanent. p_search = email or player name.
create or replace function public.admin_chat_mute(p_search text, p_hours int default 24, p_reason text default null)
returns jsonb
language plpgsql
security definer
set search_path to 'public'
as $$
declare uid uuid; untilts timestamptz;
begin
  select u.id into uid from auth.users u left join public.profiles p on p.user_id = u.id
   where lower(u.email) = lower(p_search) or lower(p.username) = lower(p_search) limit 1;
  if uid is null then return jsonb_build_object('error', 'user not found'); end if;
  untilts := case when p_hours is null then null else now() + make_interval(hours => p_hours) end;
  insert into public.chat_mutes (user_id, until, reason) values (uid, untilts, p_reason)
  on conflict (user_id) do update set until = excluded.until, reason = excluded.reason, created_at = now();
  insert into public.admin_actions (user_id, action, reason) values (uid, 'chat_mute', p_reason);
  return jsonb_build_object('ok', true, 'user_id', uid, 'until', untilts);
end;
$$;
revoke all on function public.admin_chat_mute(text, int, text) from public, anon, authenticated;

create or replace function public.admin_chat_unmute(p_search text)
returns jsonb
language plpgsql
security definer
set search_path to 'public'
as $$
declare uid uuid;
begin
  select u.id into uid from auth.users u left join public.profiles p on p.user_id = u.id
   where lower(u.email) = lower(p_search) or lower(p.username) = lower(p_search) limit 1;
  if uid is null then return jsonb_build_object('error', 'user not found'); end if;
  delete from public.chat_mutes where user_id = uid;
  insert into public.admin_actions (user_id, action, reason) values (uid, 'chat_unmute', null);
  return jsonb_build_object('ok', true);
end;
$$;
revoke all on function public.admin_chat_unmute(text) from public, anon, authenticated;

-- ---------------------------------------------------------------
-- HOW TO USE (change the values; none of this runs by itself):
--   See open reports:     select * from public.admin_chat_reports();
--   See all reports:      select * from public.admin_chat_reports('all', 100);
--   Mute 24 hours:        select public.admin_chat_mute('PlayerName', 24, 'insults');
--   Mute for ever:        select public.admin_chat_mute('PlayerName', null, 'repeated abuse');
--   Unmute:               select public.admin_chat_unmute('PlayerName');
--   Close a report:       select public.admin_resolve_report(12, 'actioned', 'muted 24h');
--   Ban the account:      select public.admin_ban('mail@x.com', 72, 'harassment');   (commit 37)
--   Who is muted now:     select user_id, until, reason from public.chat_mutes where until is null or until > now();
