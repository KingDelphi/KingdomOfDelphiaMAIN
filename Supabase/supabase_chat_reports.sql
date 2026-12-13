-- Commit 55: chat reports. Players send /report Name reason in the game.
-- The report keeps the last chat lines of that player as seen by the reporter.
-- Only the server can read the table: review it in Supabase > Table Editor > chat_reports.

create table if not exists public.chat_reports (
  id bigint generated always as identity primary key,
  created_at timestamptz not null default now(),
  reporter_id uuid not null,
  reporter_name text not null,
  reported_name text not null,
  server text not null default '',
  reason text not null,
  evidence jsonb not null default '[]'::jsonb,
  status text not null default 'open'   -- open | reviewed | actioned | dismissed
);

alter table public.chat_reports enable row level security;
revoke all on public.chat_reports from anon, authenticated;

create index if not exists chat_reports_reporter_idx on public.chat_reports (reporter_id, created_at desc);
create index if not exists chat_reports_reported_idx on public.chat_reports (reported_name, created_at desc);

create or replace function public.report_chat(
  p_server text, p_reporter_name text, p_reported_name text, p_reason text, p_evidence jsonb)
returns jsonb
language plpgsql
security definer
set search_path to 'public'
as $$
declare
  uid uuid := auth.uid();
  rn text := btrim(coalesce(p_reporter_name, ''));
  dn text := btrim(coalesce(p_reported_name, ''));
  rs text := btrim(coalesce(p_reason, ''));
  ev jsonb := coalesce(p_evidence, '[]'::jsonb);
begin
  if uid is null then raise exception 'not logged in'; end if;

  if char_length(rn) not between 1 and 40 or char_length(dn) not between 1 and 40
     or char_length(rs) not between 3 and 200
     or jsonb_typeof(ev) <> 'array' or jsonb_array_length(ev) > 10 or char_length(ev::text) > 4000
     or lower(rn) = lower(dn) then
    raise exception 'invalid report';
  end if;

  -- limits: 3 reports per 10 minutes, 10 per day, and one per player every 10 minutes
  if (select count(*) from public.chat_reports where reporter_id = uid and created_at > now() - interval '10 minutes') >= 3
     or (select count(*) from public.chat_reports where reporter_id = uid and created_at > now() - interval '1 day') >= 10
     or exists (select 1 from public.chat_reports where reporter_id = uid and lower(reported_name) = lower(dn)
                and created_at > now() - interval '10 minutes') then
    raise exception 'too many reports';
  end if;

  insert into public.chat_reports (reporter_id, reporter_name, reported_name, server, reason, evidence)
  values (uid, left(rn, 40), left(dn, 40), left(coalesce(p_server, ''), 60), rs, ev);

  return jsonb_build_object('ok', true);
end;
$$;

revoke all on function public.report_chat(text, text, text, text, jsonb) from public, anon;
grant execute on function public.report_chat(text, text, text, text, jsonb) to authenticated;

-- To review (SQL editor):
-- select created_at, reporter_name, reported_name, reason, evidence, status
-- from public.chat_reports where status = 'open' order by created_at desc;
