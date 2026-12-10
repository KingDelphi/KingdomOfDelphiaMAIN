-- Kingdom of Delphia - Commit 39 (parte 1): AUDITORIA DE SEGURIDAD. Solo LEE, no cambia nada.
-- Pegar en Supabase > SQL Editor > Run. Te muestra una lista; copia TODAS las filas y mandamelas.
-- Lo que busco: tablas sin RLS, tablas que "anon" puede escribir y funciones que cualquiera puede llamar.

select 'TABLE' as kind,
       c.relname as name,
       'rls=' || c.relrowsecurity
       || ' | anon: select=' || has_table_privilege('anon', c.oid, 'select')
       || ' write=' || (has_table_privilege('anon', c.oid, 'insert') or has_table_privilege('anon', c.oid, 'update') or has_table_privilege('anon', c.oid, 'delete'))
       || ' | authenticated: select=' || has_table_privilege('authenticated', c.oid, 'select')
       || ' write=' || (has_table_privilege('authenticated', c.oid, 'insert') or has_table_privilege('authenticated', c.oid, 'update') or has_table_privilege('authenticated', c.oid, 'delete'))
       as detail
from pg_class c join pg_namespace n on n.oid = c.relnamespace
where n.nspname = 'public' and c.relkind in ('r', 'p')
union all
select 'FUNCTION',
       p.proname || '(' || pg_get_function_identity_arguments(p.oid) || ')',
       'security_definer=' || p.prosecdef
       || ' | anon_can_run=' || has_function_privilege('anon', p.oid, 'execute')
       || ' | authenticated_can_run=' || has_function_privilege('authenticated', p.oid, 'execute')
from pg_proc p join pg_namespace n on n.oid = p.pronamespace
where n.nspname = 'public' and p.prokind = 'f'
union all
select 'POLICY', pol.tablename || ' / ' || pol.policyname, pol.cmd || ' | roles=' || pol.roles::text || ' | using=' || coalesce(pol.qual, '-')
from pg_policies pol where pol.schemaname = 'public'
order by 1, 2;
