-- Commit 63b: resumen de administrador COMPLETO (solo lectura). Reemplaza admin_stats() del commit 63.
-- No muestra correos ni textos de chat. Pegar TODO en Supabase > SQL Editor > Run. Se puede correr mas de una vez.
-- Uso:  select jsonb_pretty(public.admin_stats());
-- Requiere: commits 14, 20, 29, 55, 56, 57, 60 (tablas profiles, premium_grants, account_backpacks, chat_reports, quest_claims, chat_mutes, npc_chat_log).

create or replace function public.admin_stats()
returns jsonb
language sql
stable
security definer
set search_path = public
as $$
  select jsonb_build_object(
    'generated_at', now(),
    'generated_at_monterrey', (now() at time zone 'America/Monterrey'),

    'accounts', jsonb_build_object(
      'total',            (select count(*) from auth.users),
      'new_1h',           (select count(*) from auth.users where created_at > now() - interval '1 hour'),
      'new_24h',          (select count(*) from auth.users where created_at > now() - interval '24 hours'),
      'new_7d',           (select count(*) from auth.users where created_at > now() - interval '7 days'),
      'new_30d',          (select count(*) from auth.users where created_at > now() - interval '30 days'),
      'first_account_at', (select min(created_at) from auth.users),
      'latest_account_at',(select max(created_at) from auth.users),
      'with_username',    (select count(*) from public.profiles),
      'banned_now',       (select count(*) from auth.users where banned_until > now()),
      'bans_ever',        (select count(*) from public.admin_actions where action = 'ban')
    ),

    'activity', jsonb_build_object(
      'active_1h',  (select count(*) from auth.users where last_sign_in_at > now() - interval '1 hour'),
      'active_24h', (select count(*) from auth.users where last_sign_in_at > now() - interval '24 hours'),
      'active_7d',  (select count(*) from auth.users where last_sign_in_at > now() - interval '7 days'),
      'active_30d', (select count(*) from auth.users where last_sign_in_at > now() - interval '30 days'),
      'returned_after_1_day_approx', (select count(*) from auth.users where last_sign_in_at >= created_at + interval '1 day'),
      'only_first_visit_approx',     (select count(*) from auth.users where last_sign_in_at is null or last_sign_in_at <= created_at + interval '5 minutes'),
      'accounts_with_10plus_saved_keys', (select count(*) from (select user_id from public.player_data group by user_id having count(*) >= 10) t),
      'saved_rows_total', (select count(*) from public.player_data)
    ),

    'npc_ai', jsonb_build_object(
      'turns_1h',   (select count(*) from public.npc_chat_log where created_at > now() - interval '1 hour'),
      'turns_24h',  (select count(*) from public.npc_chat_log where created_at > now() - interval '24 hours'),
      'turns_7d',   (select count(*) from public.npc_chat_log where created_at > now() - interval '7 days'),
      'turns_all_time', (select count(*) from public.npc_chat_log),
      'players_24h',    (select count(distinct user_id) from public.npc_chat_log where created_at > now() - interval '24 hours'),
      'players_7d',     (select count(distinct user_id) from public.npc_chat_log where created_at > now() - interval '7 days'),
      'players_all_time', (select count(distinct user_id) from public.npc_chat_log),
      'avg_turns_per_player_all_time', (select round(count(*)::numeric / nullif(count(distinct user_id), 0), 1) from public.npc_chat_log),
      'busiest_hour_monterrey', (select extract(hour from created_at at time zone 'America/Monterrey')::int
                                   from public.npc_chat_log group by 1 order by count(*) desc limit 1),
      'global_daily_limit', (select value from public.app_config where key = 'npc_global_daily')
    ),

    'quests', jsonb_build_object(
      'claimed_24h', (select count(*) from public.quest_claims where claimed_at > now() - interval '24 hours'),
      'claimed_7d',  (select count(*) from public.quest_claims where claimed_at > now() - interval '7 days'),
      'claimed_all_time', (select count(*) from public.quest_claims),
      'players_with_claims', (select count(distinct user_id) from public.quest_claims),
      'by_quest', (select coalesce(jsonb_object_agg(quest_id, n), '{}'::jsonb)
                     from (select quest_id, count(*) n from public.quest_claims group by quest_id) q)
    ),

    'heroes_and_servers', jsonb_build_object(
      'accounts_by_server', (select coalesce(jsonb_object_agg(server, n), '{}'::jsonb)
                               from (select m[1] as server, count(distinct user_id) n
                                       from (select user_id, regexp_match(key, '^HeroTavern_([^_]+)_([^_]+)_(.+)$') m from public.player_data where key like 'HeroTavern\_%') x
                                      where m is not null group by m[1]) s),
      'players_by_hero', (select coalesce(jsonb_object_agg(hero, n), '{}'::jsonb)
                            from (select m[3] as hero, count(distinct user_id) n
                                    from (select user_id, regexp_match(key, '^HeroTavern_([^_]+)_([^_]+)_(.+)$') m from public.player_data where key like 'HeroTavern\_%') x
                                   where m is not null group by m[3]) h)
    ),

    'languages', (select coalesce(jsonb_object_agg(lang, n), '{}'::jsonb)
                    from (select lower(value) as lang, count(*) n from public.player_data where key like 'Lang\_%' group by lower(value)) l),

    'moderation', jsonb_build_object(
      'reports_open',    (select count(*) from public.chat_reports where status = 'open'),
      'reports_24h',     (select count(*) from public.chat_reports where created_at > now() - interval '24 hours'),
      'reports_all_time',(select count(*) from public.chat_reports),
      'reports_by_status', (select coalesce(jsonb_object_agg(status, n), '{}'::jsonb)
                              from (select status, count(*) n from public.chat_reports group by status) r),
      'mutes_active',    (select count(*) from public.chat_mutes where until is null or until > now()),
      'admin_actions_total', (select count(*) from public.admin_actions)
    ),

    'store', jsonb_build_object(
      'life_scrolls_granted_total', (select coalesce(sum(quantity), 0) from public.premium_grants where item = 'life_scroll'),
      'life_scrolls_remaining',     (select coalesce(sum(remaining), 0) from public.premium_grants where item = 'life_scroll' and expires_at > now()),
      'grants_by_source', (select coalesce(jsonb_object_agg(source, n), '{}'::jsonb)
                             from (select source, count(*) n from public.premium_grants group by source) g),
      'backpacks_granted_total', (select count(*) from public.account_backpacks),
      'accounts_with_backpacks', (select count(distinct user_id) from public.account_backpacks)
    )
  );
$$;
revoke all on function public.admin_stats() from public, anon, authenticated;

-- Por dia (hora de Monterrey), ahora con mas columnas
drop function if exists public.admin_stats_daily(int);
create or replace function public.admin_stats_daily(p_days int default 14)
returns table (day date, new_accounts bigint, players_signed_in bigint, npc_turns bigint, npc_players bigint, quests_claimed bigint, chat_reports bigint)
language sql
stable
security definer
set search_path = public
as $$
  select d::date,
         (select count(*) from auth.users u where (u.created_at at time zone 'America/Monterrey')::date = d::date),
         (select count(*) from auth.users u where (u.last_sign_in_at at time zone 'America/Monterrey')::date = d::date),
         (select count(*) from public.npc_chat_log n where (n.created_at at time zone 'America/Monterrey')::date = d::date),
         (select count(distinct n.user_id) from public.npc_chat_log n where (n.created_at at time zone 'America/Monterrey')::date = d::date),
         (select count(*) from public.quest_claims c where (c.claimed_at at time zone 'America/Monterrey')::date = d::date),
         (select count(*) from public.chat_reports r where (r.created_at at time zone 'America/Monterrey')::date = d::date)
  from generate_series((now() at time zone 'America/Monterrey')::date - (greatest(1, least(p_days, 90)) - 1),
                       (now() at time zone 'America/Monterrey')::date, interval '1 day') as d
  order by d desc;
$$;
revoke all on function public.admin_stats_daily(int) from public, anon, authenticated;
