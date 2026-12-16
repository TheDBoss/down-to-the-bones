import os
INK="#1e1a16"
H='<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24" fill="none" stroke="%s" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round">'%INK
T='</svg>'
F='fill="%s" fill-opacity=".22"'%INK
icons={
# espada + escudo
"espada_escudo": f'<path d="M13 3l4 0 0 4-8 8" {F}/><path d="M13 3L5 11M7 13l4 4M5 15l-2 2M9 11l-3 3"/><path d="M14 13h6v4c0 2-1.5 3.5-3 4-1.5-.5-3-2-3-4z" {F}/>',
"cajado": f'<path d="M5 21L15 11"/><circle cx="17.5" cy="6.5" r="3.2" {F}/><path d="M17.5 1.8v1M22.2 6.5h-1M13 4l.8.8M21 11l-.8-.8"/><path d="M13 11.5l2 2"/>',
"armadura_leve": f'<path d="M8 4l2 2h4l2-2 3 2-2 4v10H7V10L5 6z"/><path d="M12 6v14"/>',
"armadura_media": f'<path d="M7 3l2 2h6l2-2 3 3-2 4v10H6V10L4 6z" {F}/><path d="M12 5v15M8 13h8"/>',
"armadura_pesada": f'<path d="M7 3l2 2h6l2-2 3 3-2 4v10H6V10L4 6z" {F}/><path d="M12 5v15M7 10h10M7 14h10M7 18h10"/><path d="M3 6l4 1M21 6l-4 1"/>',
"botas_comuns": f'<path d="M8 3h5v10l6 3v4H6l1-4z" {F}/><path d="M8 8h5M6 18h13"/>',
"lanterna": f'<path d="M10 3h4M12 3v2"/><path d="M8 7h8l-1 2v8l1 2H8l1-2V9z" {F}/><path d="M12 11c-1 1.5-1 3 0 4 1-1 1-2.5 0-4z"/>',
"sino": f'<path d="M12 3v2"/><path d="M6 17c1-2 1-4 1-6a5 5 0 0110 0c0 2 0 4 1 6z" {F}/><path d="M4 17h16M10.5 20a1.5 1.5 0 003 0"/>',
"bolsa": f'<path d="M9 5h6M10 5l-1 3M14 5l1 3"/><path d="M6 10c0-1 1-2 2-2h8c1 0 2 1 2 2l1 8c0 1.5-1 3-3 3H8c-2 0-3-1.5-3-3z" {F}/><path d="M8 13h8"/>',
"mochila": f'<path d="M8 6a4 4 0 018 0"/><rect x="5" y="6" width="14" height="15" rx="3" {F}/><path d="M8 13h8v5H8z"/>',
"bolso_magico": f'<path d="M6 8h12l-1 12H7z" {F}/><path d="M9 8V6a3 3 0 016 0v2"/><path d="M12 11l1 2 2 .3-1.5 1.4.4 2.1-1.9-1-1.9 1 .4-2.1L9 13.3l2-.3z"/>',
"pocao_vida": f'<path d="M10 3h4M10.5 3v5L6 16a3 3 0 002.6 5h6.8A3 3 0 0018 16l-4.5-8V3"/><path d="M7.5 14h9l1.2 2.5a2.5 2.5 0 01-2.3 3.5H8.6a2.5 2.5 0 01-2.3-3.5z" fill="#7a1e1a" fill-opacity=".75" stroke="none"/><path d="M7.5 14h9"/>',
"pergaminho_fogo": f'<path d="M7 4h11v14a2 2 0 01-2 2H6" {F}/><path d="M7 4a2 2 0 00-2 2v1h2M6 20a2 2 0 01-2-2v-1h10v1a2 2 0 002 2"/><path d="M12.5 8c-2 2-2 4 0 5.5 2-1.5 2-3.5 0-5.5z" fill="#7a1e1a" fill-opacity=".7"/>',
"ouro": f'<ellipse cx="12" cy="8" rx="7" ry="3" {F}/><path d="M5 8v4c0 1.7 3.1 3 7 3s7-1.3 7-3V8M5 12v4c0 1.7 3.1 3 7 3s7-1.3 7-3v-4"/>',
"osso": f'<path d="M7.5 9.5l7 7" stroke-width="3.2"/><path d="M7.5 9.5l7 7" stroke="#e6dac0" stroke-width="1"/><circle cx="6" cy="10.5" r="2" {F}/><circle cx="8.5" cy="8" r="2" {F}/><circle cx="15.5" cy="18" r="2" {F}/><circle cx="18" cy="15.5" r="2" {F}/>',
"ferro": f'<path d="M4 17l3-7h10l3 7z" {F}/><path d="M7 10l2-3h6l2 3M4 17h16"/>',
"cristal": f'<path d="M7 4h10l4 5-9 11L3 9z" {F}/><path d="M3 9h18M9 4l3 5 3-5M12 9v11"/>',
"chave": f'<circle cx="7.5" cy="12" r="3.5" {F}/><path d="M11 12h10M17 12v3M20 12v2"/>',
"olho_hidra": f'<path d="M2 12c3-5 7-7 10-7s7 2 10 7c-3 5-7 7-10 7s-7-2-10-7z" {F}/><ellipse cx="12" cy="12" rx="1.6" ry="4" fill="{INK}"/><path d="M12 2v2M5 4l1.5 1.5M19 4l-1.5 1.5"/>',
"cranio": f'<path d="M5 11a7 7 0 0114 0v3l-2 1v3H7v-3l-2-1z" {F}/><circle cx="9" cy="12" r="1.7" fill="{INK}"/><circle cx="15" cy="12" r="1.7" fill="{INK}"/><path d="M10 18v2M14 18v2M12 15l-1 1.5h2z"/>',
"portal": f'<path d="M6 21V10a6 6 0 0112 0v11" {F}/><path d="M9 21v-9a3 3 0 016 0v9M4 21h16"/>',
}
for k,v in icons.items(): open(f"svg/{k}.svg","w").write(H+v+T)
print(len(icons))
