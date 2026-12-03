"""Regression checks for mandatory context, checkpoint preservation and searchable index coverage."""
import importlib.util
from pathlib import Path
import tempfile
import unittest

TOOLS = Path(__file__).resolve().parents[1]


def module(name):
    spec = importlib.util.spec_from_file_location(name, TOOLS / (name + '.py'))
    result = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(result)
    return result


hook = module('agent_workflow_hook')
index = module('build_code_index')


class WorkflowTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        (self.root / 'AGENTS.md').write_text('REGRA OBRIGATÓRIA', encoding='utf-8')
        (self.root / 'HANDOFF.md').write_text('# HANDOFF\n\nNota de outro agente.\n', encoding='utf-8')

    def test_context_contains_required_notes_and_index_lookup(self):
        result = hook.context(self.root, {'session_id': 'a', 'hook_event_name': 'UserPromptSubmit'})
        text = result['hookSpecificOutput']['additionalContext']
        for expected in ('REGRA OBRIGATÓRIA', 'Nota de outro agente.', 'Documentation/CODE_INDEX.md', '--session "a"'):
            self.assertIn(expected, text)

    def test_missing_notes_fail_instead_of_silently_skipping(self):
        (self.root / 'HANDOFF.md').unlink()
        with self.assertRaises(FileNotFoundError):
            hook.context(self.root, {})

    def test_stop_requires_checkpoint_and_complete_releases_it(self):
        hook.checkpoint(self.root, 'a', 'in-progress', 'Tarefa', 'Arquivo A', 'Passo B')
        self.assertEqual(hook.lifecycle(self.root, {'session_id': 'a'})['decision'], 'block')
        hook.checkpoint(self.root, 'a', 'complete', 'Tarefa', 'Validada', 'Nenhum')
        self.assertEqual(hook.lifecycle(self.root, {'session_id': 'a'}), {})

    def test_interrupt_preserves_position_other_sessions_and_manual_notes(self):
        hook.checkpoint(self.root, 'a', 'in-progress', 'Extração', 'Offset 0x123; Tools/foo.py', 'Decodificar UV')
        hook.checkpoint(self.root, 'b', 'in-progress', 'Outra tarefa', 'Arquivo B', 'Testar B')
        hook.lifecycle(self.root, {'session_id': 'a'}, interrupt=True)
        self.assertEqual(hook.load_state(self.root, 'a')['status'], 'paused')
        self.assertEqual(hook.load_state(self.root, 'b')['status'], 'in-progress')
        text = (self.root / 'HANDOFF.md').read_text(encoding='utf-8')
        for expected in ('Nota de outro agente.', 'Offset 0x123', 'Decodificar UV', 'Outra tarefa'):
            self.assertIn(expected, text)
        hook.lifecycle(self.root, {'session_id': 'a'}, interrupt=True)
        self.assertEqual(text, (self.root / 'HANDOFF.md').read_text(encoding='utf-8'))

    def test_subagent_checkpoint_isolated_from_parent(self):
        context = hook.context(self.root, {'session_id': 'a', 'hook_event_name': 'SubagentStart', 'agent_type': 'graph_explorer'})
        self.assertIn('--session "a/subagent-graph_explorer-', context['hookSpecificOutput']['additionalContext'])
        hook.checkpoint(self.root, 'a/child', 'in-progress', 'Subtarefa', 'Arquivo C', 'Próximo C')
        self.assertEqual(hook.lifecycle(self.root, {'session_id': 'a'}), {})
        self.assertEqual(hook.lifecycle(self.root, {'session_id': 'a', 'agent_id': 'child'})['decision'], 'block')

    def test_stop_continuation_cannot_loop_forever(self):
        hook.checkpoint(self.root, 'a', 'in-progress', 'Tarefa', 'Onde parou', 'Próximo')
        self.assertEqual(hook.lifecycle(self.root, {'session_id': 'a', 'stop_hook_active': True}), {})
        self.assertEqual(hook.load_state(self.root, 'a')['status'], 'paused')

    def test_csharp_methods_include_multiline_implicit_and_overloads_not_calls(self):
        script = self.root / 'Example.cs'
        script.write_text('''/// <summary>Owns a feature.</summary>
class Example {
 private static readonly (string, string)[] Labels = {};
 void OnGUI() { }
 public static int
 Calculate(int value) { return value; }
 public int Calculate() { return Calculate(1); }
 private void Caller() {
   Calculate();
   if (true) Calculate();
   return;
 }
 // void Fake() {}
 string text = "void AlsoFake() {}";
}
''', encoding='utf-8')
        description, methods = index.describe_cs(script)
        self.assertEqual(description, 'Owns a feature.')
        self.assertEqual([m.split(':')[0] for m in methods], ['OnGUI', 'Calculate', 'Calculate', 'Caller'])

    def test_recursive_python_and_forbidden_directory_pruning(self):
        (self.root / 'Tools/nested').mkdir(parents=True)
        (self.root / 'Tools/nested/utility.py').write_text('def extract():\n    pass\n', encoding='utf-8')
        (self.root / 'Tools/Library').mkdir()
        (self.root / 'Tools/Library/forbidden.py').write_text('raise RuntimeError()', encoding='utf-8')
        found = index.script_files(self.root / 'Tools', '.py')
        self.assertEqual([p.name for p in found], ['utility.py'])
        self.assertEqual(index.python_methods(found[0]), ['extract:1'])


if __name__ == '__main__':
    unittest.main()
