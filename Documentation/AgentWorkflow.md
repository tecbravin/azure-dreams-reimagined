# Fluxo obrigatório dos agentes

Antes de cada tarefa: ler `AGENTS.md` e `HANDOFF.md`; buscar uma palavra em `Documentation/CODE_INDEX.md`; consultar Graphify conforme as regras do workspace. O índice é gerado, não deve ser carregado inteiro nem editado manualmente.

## Hooks locais do Codex

`.codex/hooks.json` existe no projeto Unity e na raiz do workspace. Os comandos apontam para `Tools/agent_workflow_hook.py` deste checkout. Se mover o projeto, ajuste esses caminhos absolutos e revise novamente os hooks.

- `SessionStart`, `UserPromptSubmit`: leem AGENTS/HANDOFF e acrescentam o conteúdo ao contexto, junto da instrução de busca no índice e do comando de checkpoint com o identificador da sessão.
- `SubagentStart`: fornece as mesmas notas com uma chave de checkpoint própria; não reutiliza a chave do agente principal quando o evento não informa agent_id. O subagente deve registrar a conclusão manualmente. Não há associação presumida entre eventos de subagentes sem identificador estável.
- `Stop`: se existe checkpoint in-progress da sessão, pede ao agente que o conclua ou registre a pausa antes de finalizar. Não pede confirmação ao usuário. Impede loop infinito: uma segunda parada preserva o último checkpoint como paused.
- `Interrupt`, `SessionEnd`: preservam o último checkpoint ativo como paused no HANDOFF. Um encerramento abrupto de processo que não execute hooks não pode ser capturado; por isso registrar checkpoints durante o trabalho continua obrigatório.

O hook não inventa onde o agente parou nem interpreta um transcript. A nota automática identifica explicitamente que usa o último checkpoint escrito. As atualizações preservam notas de outros agentes e usam bloqueio/replace atômico. O estado auxiliar fica em `.codex/workflow-state/`, ignorado pelo Git; o handoff legível fica em `HANDOFF.md`.

Exemplo (usar o --session exato informado pelo hook):

```powershell
python Tools/agent_workflow_hook.py checkpoint --session "sessao" --status in-progress --task "Corrigir recurso" --where "Tools/extrator.py; ROM offset 0x123; extração iniciada" --next "Conferir CLUT e renderizar"
python Tools/agent_workflow_hook.py checkpoint --session "sessao" --status paused --task "Corrigir recurso" --where "Extraído; render ainda não validado" --next "Executar validação isolada"
python Tools/agent_workflow_hook.py checkpoint --session "sessao" --status complete --task "Corrigir recurso" --where "Implementado e validado; arquivos ..." --next "Nenhum passo pendente desta tarefa"
```

## Revisão necessária para ativação

O Codex exige revisão/confiança da definição exata de hooks locais. Abra o Codex CLI neste projeto e use `/hooks` para revisar e confiar nas definições. Não usar bypass de confiança. Alterar um hook exige nova revisão. Configuração e testes locais não equivalem à ativação automática na sessão já aberta. Fonte: [documentação oficial de hooks do Codex](https://learn.chatgpt.com/docs/hooks#review-and-trust-hooks).

## Índice e validação

`python Tools/build_code_index.py` cobre todos os C# sob Assets/Tools, Python recursivo sob Tools e todas as pastas de Resources/StreamingAssets/Data, sem limite de 40 métodos ou de profundidade. As pastas proibidas e caches são podadas antes da enumeração. Métodos C# são detectados lexicalmente no corpo dos tipos; não substitui o compilador/Graphify. Funções Python são obtidas por AST. Resumos sem documentação são marcados como inferidos do nome.

Validação: `python -m unittest discover -s Tools/tests -p test_project_workflow.py -v`. Testa contexto obrigatório, arquivos ausentes, parada/conclusão, interrupção sem perder notas de outras sessões, isolamento de subagentes, prevenção de loop, métodos C# e Python recursivo/exclusões. Também foram verificados TOML/JSON, execução dos comandos de hooks com stdin/stdout JSON e presença de todos os caminhos no índice.
