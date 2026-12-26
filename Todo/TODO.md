## Traversal

- Ledge grab (Pending): refazer do zero, sem reutilizar a implementação removida. Definir uma forma explícita e fácil de autorizar superfícies agarráveis, incluindo bordas de `MeshCollider`; permitir deslocamento lateral contínuo pelas bordas, com validação segura de extremidades e cantos. Incluir soltura e salto direcional, animações/alinhamento, ferramentas de configuração no Editor, custo baixo de física e testes de movimento em cena. Revisar a integração com `HandLadder` para evitar disputa de controle.

## Outros itens existentes

- Audio (Pending): implementar reverberacao dinamica leve. Usar um ambiente global como base, volumes de regiao com presets e transicao suave, e raycasts periodicos entre fontes 3D relevantes e o jogador para detectar oclusao (atenuar som direto e agudos). Escalonar/limitar os raycasts por frame e ignorar fontes distantes ou de baixa prioridade; manter UI e dialogos 2D fora do processamento. Regioes sobrepostas devem resolver por prioridade. Nao tentar estimar reverberacao completa por raycast; medir o custo no Profiler antes de aumentar frequencia ou quantidade de raios.

- Dialogo/Cutscene (Pending): integrar DialogueController a Timeline. Um Signal deve abrir uma fala modal, pausar somente o PlayableDirector, retomar a Timeline ao confirmar e concluir corretamente quando a cutscene for pulada. Nao implementar ate a proxima iteracao de dialogos em cutscene.

- No futuro, salvar o moveset atual apenas junto ao save, para carregar o jogo com a arma que o jogador estava usando.


- Reavaliar o sistema de corrida removido: decidir se vale recolocar no futuro e redesenhar para manter o controle do jogador claro e responsivo.
