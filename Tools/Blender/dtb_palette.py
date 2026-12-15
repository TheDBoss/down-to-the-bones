"""Paleta mestre do Down to the Bones (Docs/arte/guia-de-estilo.md).

Uma paleta só para o jogo inteiro: todo modelo próprio usa estas células, assim o Unity
desenha em lote com um material. Formato do lpm: (nome, cor, metálico, rugosidade[, emissão]).
Mudou uma cor aqui, mude também a tabela do guia de estilo.
"""

ENTRIES = [
    # pedra e chão (frios, médios: o cenário fica atrás dos personagens)
    ("stone_dark", "#383b4a", 0.0, 0.95),
    ("stone", "#565a6c", 0.0, 0.92),
    ("stone_light", "#7c8194", 0.0, 0.90),
    ("floor", "#4b4f61", 0.0, 0.95),
    ("moss", "#56723c", 0.0, 0.95),
    # madeira
    ("wood_dark", "#5c3920", 0.0, 0.80),
    ("wood", "#80502c", 0.0, 0.75),
    ("wood_light", "#a8744a", 0.0, 0.75),
    # metal
    ("iron_dark", "#4d5058", 0.2, 0.65),
    ("iron", "#8a8f98", 0.2, 0.55),
    ("gold", "#e8b83e", 0.3, 0.40),
    ("rust", "#8c4a2a", 0.2, 0.85),
    # osso e sombra
    ("bone", "#ddd2b2", 0.0, 0.70),
    ("bone_shadow", "#ada17f", 0.0, 0.75),
    ("black", "#141212", 0.0, 0.90),
    # personagem (cores saturadas: o jogador tem que saltar do cenário)
    ("skin", "#f0c09a", 0.0, 0.80),
    ("hair", "#3b2a20", 0.0, 0.85),
    ("cloth_teal", "#33a89a", 0.0, 0.85),
    ("cloth_red", "#b2373a", 0.0, 0.85),
    ("leather", "#6e4a30", 0.0, 0.80),
    ("cloth_cream", "#e6dcc0", 0.0, 0.85),
    # fogo e brilho (emissivos)
    ("flame_core", "#ffe08a", 0.0, 0.50, 6.0),
    ("flame", "#ff8a2b", 0.0, 0.50, 4.0),
    ("soul", "#7fe8ff", 0.0, 0.50, 5.0),
    # raridade (sempre nesta ordem; também usada na UI)
    ("rar_common", "#a3a8ae", 0.0, 0.60),
    ("rar_uncommon", "#4cc35a", 0.0, 0.60),
    ("rar_rare", "#3d8bff", 0.0, 0.60),
    ("rar_epic", "#a855f7", 0.0, 0.60),
    ("rar_legendary", "#f5b83d", 0.0, 0.60),
    ("rar_seasonal", "#e8383b", 0.0, 0.60),
    ("potion", "#e0405a", 0.0, 0.30, 1.5),
    ("glass", "#b8e6f0", 0.0, 0.20),
]

RARITIES = ["rar_common", "rar_uncommon", "rar_rare", "rar_epic", "rar_legendary", "rar_seasonal"]
RARITY_NAMES_PT = ["Comum", "Incomum", "Raro", "Épico", "Lendário", "Sazonal"]
