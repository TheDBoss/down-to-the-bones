# Método de direção de arte com IA

Resumo do vídeo "Como Eu Crio a DIREÇÃO DE ARTE dos Meus Jogos USANDO IA!" (MagmaDev, patrocinado pela Higgsfield), adaptado ao Down to the Bones.
Lá ele usa o Higgsfield MCP, que é pago. Aqui usamos o ComfyUI local, que é grátis (FLUX schnell para concept, TripoSG e Hunyuan3D 2.1 para 3D).

## As ideias que valem para nós
1. **A IA lê o projeto antes de gerar.** Ela lê o GDD, as telas e as imagens existentes e monta **hipóteses visuais**: duas variações para cada tela principal (masmorra, base, menu, combate, pós-extração). Nada de prompt genérico.
2. **Gerar em camadas.** Primeiro o cenário sem HUD; depois a HUD por cima, usando o cenário como referência.
3. **Criticar forma antes de cor.** A cada rodada, olhar silhueta, hierarquia visual, escolha de cores e quantidade de detalhe. Se ficou genérico ou exagerado, gerar de novo mudando a especificação.
4. **Ir para o meio-termo.** Exemplo dele: personagens mais flat com cel shading e cenários mais detalhados; tema escuro com cores frias predominando e acentos vibrantes. Sem textura pesada demais, sem tudo claro e "lavado".
5. **Lições de UI:**
   - Fundo escuro não precisa de moldura escura, porque o próprio fundo já dá contraste.
   - Fundo escuro com moldura vibrante parece site, não jogo.
   - Fundo escuro com HUD escura fica sem contraste e sem hierarquia.
   - Solução que deu certo para ele: carta preta, que fica branca quando selecionada (a borda só aparece no foco).
6. **Concept para virar 3D tem regras próprias:**
   - **Luz neutra, sem sombra pintada.** A imagem vai virar malha e textura, e a textura não pode ter luz embutida.
   - Fundo transparente, com uma cópia em fundo escuro e outra em fundo claro para testar contraste (ele fez isso com Pillow).
   - Corpo não pode ser compacto demais, senão não dá para animar depois. Precisa de articulações legíveis.
7. **O que gerar como.** Props simples e quadrados ficam bons feitos por código no Blender. Personagens e monstros complexos ficaram muito melhores com IA de imagem para 3D.
8. **Modelo caro para o concept inicial, modelo barato para as edições.**
9. **Fechar com uma prancha:** antes e depois, paleta escolhida, aprovados e descartados, tudo na estética do jogo.
10. **O que separa um jogo autoral de "AI slop" é a direção:** game design e direção de arte decididos por uma pessoa, com a IA executando.

## Como aplicamos aqui
- Prompts de concept em `Tools/ComfyUI/prompts.json`, com o estilo comum em `Tools/ComfyUI/gen_concept.py` (luz neutra, pose A, um objeto por imagem).
- O Luiz aprova ou recusa cada hipótese. Eu mudo a especificação e gero de novo.
- Os aprovados viram 3D (TripoSG mais Hunyuan3D 2.1 Paint) e eu limpo no Blender para o orçamento de `Docs/desempenho.md`.
