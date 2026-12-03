"""Load mandatory project notes and preserve explicit per-session work checkpoints."""
import argparse
from contextlib import contextmanager
from datetime import datetime
import hashlib
import json
import os
from pathlib import Path
import sys
import time
import uuid

PROJECT = Path(__file__).resolve().parents[1]


def clean(value):
    return ' '.join(str(value).split())


def key(session):
    return hashlib.sha256(session.encode()).hexdigest()[:20]


def state_path(project, session):
    return project / '.codex/workflow-state' / (key(session) + '.json')


@contextmanager
def handoff_lock(project):
    lock = project / '.codex/workflow-state/handoff.lock'
    lock.parent.mkdir(parents=True, exist_ok=True)
    deadline = time.monotonic() + 1.5
    while True:
        try:
            descriptor = os.open(lock, os.O_CREAT | os.O_EXCL | os.O_WRONLY)
            break
        except FileExistsError:
            if time.monotonic() >= deadline:
                raise RuntimeError('HANDOFF lock ocupado; tente novamente sem sobrescrever outro agente.')
            time.sleep(.02)
    try:
        yield
    finally:
        os.close(descriptor)
        lock.unlink(missing_ok=True)


def load_state(project, session):
    path = state_path(project, session)
    return json.loads(path.read_text(encoding='utf-8')) if path.exists() else {}


def checkpoint(project, session, status, task, where, next_step):
    state = dict(session=session, status=status, task=clean(task), where=clean(where),
                 next_step=clean(next_step), date=datetime.now().astimezone().isoformat(timespec='seconds'))
    marker = key(session)
    start, end = f'<!-- workflow:{marker} -->', f'<!-- /workflow:{marker} -->'
    block = (f'{start}\n- [{status}] {state["task"]} ({state["date"]})\n'
             f'  - Onde parou: {state["where"]}\n  - Próximo passo: {state["next_step"]}\n{end}\n')
    with handoff_lock(project):
        handoff = project / 'HANDOFF.md'
        text = handoff.read_text(encoding='utf-8') if handoff.exists() else '# HANDOFF.md\n'
        if start in text:
            begin = text.index(start)
            finish = text.index(end, begin) + len(end)
            text = text[:begin] + text[finish:].lstrip('\n')
        heading = '## Checkpoints de sessões'
        if heading not in text:
            text = text.rstrip() + '\n\n' + heading + '\n'
        text = text.rstrip() + '\n\n' + block
        temp = handoff.with_name('HANDOFF.md.workflow-tmp')
        temp.write_text(text, encoding='utf-8')
        os.replace(temp, handoff)
        path = state_path(project, session)
        path.write_text(json.dumps(state, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    return state


def checkpoint_command(project, session):
    return f'python "{(project / "Tools/agent_workflow_hook.py").as_posix()}" checkpoint --session "{session}"'


def context(project, payload):
    event = payload.get('hook_event_name', 'UserPromptSubmit')
    session = payload.get('session_id', 'manual')
    if payload.get('agent_id'):
        session += '/' + payload['agent_id']
    elif event == 'SubagentStart':
        # This event need not expose agent_id; never reuse the parent's checkpoint key.
        session += '/subagent-' + payload.get('agent_type', 'worker') + '-' + uuid.uuid4().hex[:12]
    command = checkpoint_command(project, session)
    for name in ('AGENTS.md', 'HANDOFF.md'):
        if not (project / name).is_file():
            raise FileNotFoundError(f'Arquivo obrigatório ausente: {project / name}')
    parts = ['FLUXO OBRIGATÓRIO: leia as instruções e o handoff abaixo antes da tarefa. '
             'Pesquise primeiro Documentation/CODE_INDEX.md por uma palavra; depois siga o Graphify. '
             'Não conclua nem pare trabalho incompleto sem atualizar o HANDOFF com onde parou e próximo passo.',
             f'Antes de alterar arquivos registre checkpoint in-progress; ao concluir complete; '
             f'ao interromper paused. Comando: {command} --status in-progress '
             '--task "tarefa" --where "estado/arquivos/evidência" --next "próximo passo concreto". '
             'Repita com --status complete ou paused antes de encerrar. Não peça permissão para registrar notas.']
    for path in (project.parent / 'AGENTS.md', project / 'AGENTS.md', project / 'HANDOFF.md'):
        if path.exists():
            parts.append(f'\n--- {path.as_posix()} ---\n{path.read_text(encoding="utf-8")}')
    index = project / 'Documentation/CODE_INDEX.md'
    parts.append(f'Índice obrigatório: {index.as_posix()}. '
                 'Busca: rg -n -i "palavra" Documentation/CODE_INDEX.md. '
                 'Regenerar: python Tools/build_code_index.py. Não carregar o índice inteiro.')
    return {'hookSpecificOutput': {'hookEventName': event, 'additionalContext': '\n'.join(parts)}}


def lifecycle(project, payload, interrupt=False):
    session = payload.get('session_id', 'manual')
    if payload.get('agent_id'):
        session += '/' + payload['agent_id']
    state = load_state(project, session)
    if state.get('status') != 'in-progress':
        return {}
    if interrupt or payload.get('stop_hook_active'):
        checkpoint(project, session, 'paused', state['task'],
                   state['where'] + ' Interrupção automática: este é o último checkpoint registrado, não uma inferência do trabalho posterior.',
                   state['next_step'] + ' Conferir git diff antes de retomar.')
        return {}
    return {'decision': 'block', 'reason':
            'A sessão tem tarefa em andamento. Registre onde parou e o próximo passo no HANDOFF, '
            'ou marque complete se terminou, antes de encerrar. Use ' + checkpoint_command(project, session) +
            ' --status paused (ou complete) --task "..." --where "..." --next "...". Não solicite aprovação ao usuário.'}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('mode', choices=('context', 'stop', 'interrupt', 'checkpoint'))
    parser.add_argument('--session', default='manual')
    parser.add_argument('--status', choices=('in-progress', 'paused', 'complete'))
    parser.add_argument('--task')
    parser.add_argument('--where')
    parser.add_argument('--next', dest='next_step')
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding='utf-8')
    if args.mode == 'checkpoint':
        if not all((args.status, args.task, args.where, args.next_step)):
            parser.error('checkpoint requer --status, --task, --where e --next')
        checkpoint(PROJECT, args.session, args.status, args.task, args.where, args.next_step)
        print('HANDOFF atualizado.')
        return
    payload = json.load(sys.stdin)
    result = context(PROJECT, payload) if args.mode == 'context' else lifecycle(PROJECT, payload, args.mode == 'interrupt')
    print(json.dumps(result, ensure_ascii=False))


if __name__ == '__main__':
    main()
