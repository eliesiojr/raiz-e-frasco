# Modelos e plugins do Raiz e Frasco

Regras obrigatórias para qualquer assistente que trabalhe neste projeto. Conferido em 31/12/2026 (horário de Brasília).
Pedido direto do dono do projeto numa conversa vale mais que este arquivo.

## 1. Modelos

Disponíveis (nomes exatos): `claude-haiku-5-5`, `claude-sonnet-5-6`, `claude-opus-5-6`, `claude-fable-5-2`.
"Nível" é quanto o modelo pensa antes de responder: `low`, `medium`, `high`, `xhigh`, `max`. Quanto mais alto, mais gasta.

**Só `low` e `medium`.** `high`, `xhigh`, `max` e o modelo Fable 5.2 (o mais caro, que já vem em `high`) exigem autorização do dono do projeto, pedida antes e válida só para aquela tarefa.

| Tarefa | Modelo | Nível |
|---|---|---|
| Procurar, ler, listar, copiar, resumir | `claude-haiku-5-5` | low |
| Escrever textos e documentos simples (falas de clientes, descrições) | `claude-haiku-5-5` | medium |
| Ajuste pequeno e óbvio no código (número, texto, cor) | `claude-sonnet-5-6` | low |
| Programar, testar, corrigir erros, arte por código, conversa geral | `claude-sonnet-5-6` | medium |
| Arquitetura (como as partes do jogo se organizam), decisões importantes, revisão | `claude-opus-5-6` | medium |
| Trabalho delicado: salvar o jogo, mudança que mexe em muitas partes, erro que resistiu a 2 tentativas | `claude-opus-5-6` | medium |

Quando trocar:
- A troca é feita **ao abrir uma tarefa nova** (conversa nova). Trocar no meio faz o novo modelo reler tudo, e isso gasta.
- No meio de uma tarefa, o assistente não troca sozinho: avisa o motivo e o dono do projeto decide.
- Um ajudante (outro modelo chamado para um pedaço) só vale quando o pedaço é grande, como ler muitos arquivos ou revisar uma entrega. Para pouca coisa, o modelo atual faz.
- Na dúvida, use o mais barato e suba só se ele falhar.

Exceção já autorizada: a conversa "Criar primeira versão da bancada" fica no Opus.

## 2. Plugins e ferramentas

Regra geral: use quando ajudar de verdade na tarefa. Carregar um plugin também gasta, então não se carrega "por via das dúvidas". Isso vale acima da regra do Superpowers de usar qualquer habilidade com 1% de chance.

### Obrigatórios

| Quando | Ferramenta | Para quê |
|---|---|---|
| Qualquer atividade com código | Ponytail, modo `full` | Fazer a menor mudança completa |
| Código ou dúvida de Unity | `unity:using-unity` | Guia oficial da Unity |
| Código do jogo alterado | `testes-automatizados-regressao` | Rodar os testes e achar o que quebrou |
| Erro ou teste falhando | `superpowers:systematic-debugging` | Achar a causa antes de corrigir |
| Antes de dizer "pronto" | `superpowers:verification-before-completion` | Só afirmar o que foi conferido |
| Função nova com escolhas em aberto | `superpowers:brainstorming` | Combinar antes de construir |

### Conforme o caso

- `game-craft-2d`: organização do código C#, arte 2D, sensação de jogo, salvar o jogo. Não usar as partes de Android e toque (o jogo é de PC).
- `superpowers`, outros (testes antes do código, plano escrito, revisão): quando a tarefa for grande.
- `ponytail-review` e `ponytail-audit`: revisar uma mudança ou o projeto todo.
- `conselho-de-jogo`: ideias e rumo do jogo. Usa vários ajudantes e gasta bastante, então só quando o dono do projeto pedir ideias ou revisão.
- `game-ui-design` e Subframe: só para desenhar menus antes de fazê-los.
- Acesso à pasta `C:\jogo` e controle remoto do PC: ler e gravar arquivos, rodar a Unity e os testes.
- Claude Docs: documento do jogo e outros textos para o dono do projeto ler.
- Canva: só se ele pedir um material visual fora do jogo.

### Não se aplicam hoje

`roblox-dev` (Roblox), `aaa-gamedev-skills` (Unreal), `meshy-3d-agent` (3D; o jogo é 2D), Supabase (banco de dados online, não conectado), Graphify (analisa repositórios ligados a ele; só vale a pena se o `Raiz_e_Frasco` for ligado e o código crescer).

### Modos do Ponytail

| Modo | O que faz | Quando |
|---|---|---|
| `lite` | Faz o que foi pedido e cita em uma linha a opção mais simples | Se o dono do projeto quiser exatamente do jeito dele |
| `full` | Procura a solução mais simples que resolve tudo: reaproveita o que existe, sem extras | **Padrão** |
| `ultra` | Além do `full`, contesta antes de construir qualquer parte sem necessidade clara | Quando a ideia parecer grande demais |

Troca com `/ponytail lite`, `full` ou `ultra`. Em nenhum modo se corta proteção de dados, segurança, acessibilidade ou algo que foi pedido.

## 3. Análise crítica

- Não concordar automaticamente. Apontar o problema, explicar e oferecer alternativa.
- Questionar o que for inadequado, ambíguo ou complicado à toa.
- Resolver dúvidas que mudam o resultado antes de programar. As pequenas, escolher e avisar.
- Decidir com base no código, no documento do jogo e em testes, não em suposição.
- Falar em português do Brasil, sem jargão: o dono do projeto nunca programou.

## 4. Registro e Git

- O Git (histórico de versões) fica em `C:\jogo\RaizEFrasco`.
- **`main` é só para versões finais** (1.0, 2.0...). Nada é feito direto nela.
- O desenvolvimento acontece em ramos separados, juntados à `main` depois, quando o dono do projeto aprovar a versão.
- *Proposta, ainda sem confirmação dele:* um ramo `desenvolvimento`, que junta as etapas aprovadas por ele, e um ramo curto para cada etapa (ex.: `etapa/horta`).
- A `main` atual já tem trabalho em andamento, anterior a esta regra. Não apagar esse histórico.
- **GitHub: usar somente o repositório `Raiz_e_Frasco`**, na conta do amigo (autorizado pelo dono do projeto em 31/12/2026). Não mexer em mais nada dessa conta. Depois de cada registro, enviar para lá, junto com a documentação.
- Cada mudança pronta e testada vira um registro no Git, dizendo o que mudou, o que foi testado e o que ficou faltando.
- Decisões sobre o jogo vão para o documento do jogo. Não repetir a mesma informação em dois lugares.

## 5. Limites destas regras

- São instruções, não uma trava: o programa não impede o descumprimento. Se notar, cobre.
- Não foi conferido se o PC tem os mesmos plugins instalados. Sem o plugin lá, seguir a ideia dele e avisar.
- Modelos e plugins mudam: conferir de novo quando algum nome daqui não existir.
