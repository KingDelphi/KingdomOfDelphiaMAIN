-- Commit 58: soft "new version available" notice (does not block the game).
-- Run ONCE in Supabase > SQL Editor. Safe to run again. Requires commit 31.
-- min_version still BLOCKS old clients. latest_version only shows a small banner on the login screen.

insert into public.app_config (key, value) values ('latest_version', '0.0.0')
on conflict (key) do nothing;

create or replace function public.min_client_version()
returns jsonb
language sql
stable
security definer
set search_path = public
as $$
  select jsonb_build_object(
    'min_version',    coalesce((select value from public.app_config where key = 'min_version'), '0.0.0'),
    'latest_version', coalesce((select value from public.app_config where key = 'latest_version'), '0.0.0'),
    'download_url',   coalesce((select value from public.app_config where key = 'download_url'), ''),
    'message',        coalesce((select value from public.app_config where key = 'update_message'), '')
  );
$$;
revoke all on function public.min_client_version() from public;
grant execute on function public.min_client_version() to anon, authenticated;

-- ---------------------------------------------------------------
-- WHEN YOU UPLOAD A NEW BUILD to itch.io (change the numbers; they must match Player Settings > Version):
--   Tell players there is a new version (no block):
--     update public.app_config set value = '0.2.0' where key = 'latest_version';
--   Force everyone to update (blocks older versions):
--     update public.app_config set value = '0.2.0' where key = 'min_version';
--   Your itch.io page:
--     update public.app_config set value = 'https://kingdelphi.itch.io/kingdom-of-delphia' where key = 'download_url';
--   Check:
--     select * from public.app_config order by key;
