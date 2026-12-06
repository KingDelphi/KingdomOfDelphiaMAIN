-- Kingdom of Delphia - Commit 23: quitar del catalogo la Backpack de prueba (peso +12)
-- Pegar TODO en Supabase > SQL Editor > New query > Run. Se puede correr mas de una vez.
-- Despues de esto, el servidor rechaza esa mochila si alguien la intenta guardar.
delete from public.item_catalog
 where item_name = 'Backpack'
   and (stats ->> 'weight')::numeric = 12;

-- Comprobacion: deben quedar solo la Backpack de -200 y la Great Backpack de -350
select item_name, stats from public.item_catalog where item_name in ('Backpack', 'Great Backpack');
