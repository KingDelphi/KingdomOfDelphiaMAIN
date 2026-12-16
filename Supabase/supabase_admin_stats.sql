-- Commit 63: resumen de administrador (solo lectura). No guarda nada nuevo y no muestra correos ni textos de chat.
-- Pegar TODO en Supabase > SQL Editor > New query > Run. Se puede correr mas de una vez.
-- Requiere: commit 31 (profiles), 55 (chat_reports), 56 (quest_claims), 60 (npc_chat_log).
-- Uso:  select public.admin_stats();   -- ultimas 24 horas y 7 dias
--       select * from public.admin_stats_daily(14);   -- cuentas nuevas y activas por dia

create or replace function public.admin_stats()
returns jsonb
language sql
stable
security definer
set search_path = public
as $$
  select jsonb_build_object(
    'generated_at', now(),
    'accounts_total',     (select count(*) from auth.users),
    'accounts_new_24h',   (select count(*) from auth.users where created_at > now() - interval '24 hours'),
    'accounts_new_7d',    (select count(*) from auth.users where created_at > now() - interval '7 days'),
    'active_24h',         (select count(*) from auth.users where last_sign_in_at > now() - interval '24 hours'),
    'active_7d',          (select count(*) from auth.users where last_sign_in_at > now() - interval '7 days'),
    'never_signed_in_again', (select count(*) from auth.users where last_sign_in_at is null or last_sign_in_at <= created_at + interval '5 minutes'),
    'banned_now',         (select count(*) from auth.users where banned_until > now()),
    'npc_turns_24h',      (select count(*) from public.npc_chat_log where created_at > now() - interval '24 hours'),
    'npc_players_24h',    (select count(distinct user_id) from public.npc_chat_log where created_at > now() - interval '24 hours'),
    'npc_turns_7d',       (select count(*) from public.npc_chat_log where created_at > now() - interval '7 days'),
    'quests_claimed_24h', (select count(*) from public.quest_claims where claimed_at > now() - interval '24 hours'),
    'quests_claimed_7d',  (select count(*) from public.quest_claims where claimed_at > now() - interval '7 days'),
    'chat_reports_open',  (select count(*) from public.chat_reports where status = 'open'),
    'chat_reports_24h',   (select count(*) from public.chat_reports where created_at > now() - interval '24 hours')
  );
$$;
revoke all on function public.admin_stats() from public, anon, authenticated;

-- Por dia (hora de Monterrey): cuentas nuevas, jugadores que entraron y conversaciones con NPC
create or replace function public.admin_stats_daily(p_days int default 14)
returns table (day date, new_accounts bigint, players_signed_in bigint, npc_turns bigint)
language sql
stable
security definer
set search_path = public
as $$
  select d::date,
         (select count(*) from auth.users u where (u.created_at at time zone 'America/Monterrey')::date = d::date),
         (select count(*) from auth.users u where (u.last_sign_in_at at time zone 'America/Monterrey')::date = d::date),
         (select count(*) from public.npc_chat_log n where (n.created_at at time zone 'America/Monterrey')::date = d::date)
  from generate_series((now() at time zone 'America/Monterrey')::date - (greatest(1, least(p_days, 90)) - 1),
                       (now() at time zone 'America/Monterrey')::date, interval '1 day') as d
  order by d desc;
$$;
revoke all on function public.admin_stats_daily(int) from public, anon, authenticated;
