#!/usr/bin/env python3
"""Compile the current WrenHello dependency graph and exercise its embedded UI."""

from __future__ import annotations

import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import signal
import subprocess
import sys
import tempfile
import time
import tomllib


ROOT = Path(__file__).resolve().parents[2]

# Run after the actual Fable bundle installs its event receiver. Every successful
# command waits for the native response and the rendered DOM before continuing.
AUTOMATION = r"""
<script>
window.addEventListener('load', () => {
    let index = 0, waiting = false, failed = false, phase = 'reject';
    const steps = [
        ['4096-byte message', 'E|0', '0'],
        ['+5', 'E|5', '5'], ['−1', 'E|4', '4'], ['−5', 'E|-1', '-1'],
        ['+1', 'E|0', '0'], ['+5', 'E|5', '5'], ['Reset', 'E|0', '0'],
        ['▲', 'K', null], ['◻', 'K', null], ['+1', 'E|1', '1']
    ];
    const post = text => window.webkit.messageHandlers.wren.postMessage(text);
    const button = label => Array.from(document.querySelectorAll('button'))
        .find(element => element.textContent.trim() === label);
    const fail = reason => {
        if (failed) return;
        failed = true;
        console.error('WREN NATIVE UI FAIL: ' + reason);
        // Make the native success assertion fail before asking the app to close.
        post('A|999');
        setTimeout(() => post('X'), 100);
    };
    const dispatch = window.wrenDispatch;
    if (typeof dispatch !== 'function') { fail('event receiver missing'); return; }
    window.wrenDispatch = payload => {
        dispatch(payload);
        if (failed) return;
        if (phase === 'reject') { fail('malformed command emitted ' + payload); return; }
        if (!waiting) { fail('unexpected response ' + payload); return; }
        const step = steps[index];
        if (payload !== step[1]) { fail('response ' + payload + ', expected ' + step[1]); return; }
        waiting = false;
        setTimeout(() => {
            const counter = document.querySelector('.tabular-nums');
            if (step[2] !== null && (!counter || counter.textContent.trim() !== step[2])) {
                fail('rendered counter after ' + step[0]); return;
            }
            index++;
            if (index === steps.length) {
                const close = button('✕');
                if (!close) { fail('close button missing'); return; }
                console.log('WREN NATIVE UI PASS: events and rendered controls');
                phase = 'closing';
                close.click();
                // Commands already queued behind close must not revive dispatch.
                post('M');
                post('A|999');
            } else next();
        }, step[0] === '▲' || step[0] === '◻' ? 500 : 30);
    };
    function next() {
        if (failed) return;
        const step = steps[index];
        if (step[0] === '4096-byte message') {
            waiting = true;
            post('A|' + '0'.repeat(4094));
            return;
        }
        const control = button(step[0]);
        if (!control) { fail('button ' + step[0] + ' missing'); return; }
        waiting = true;
        control.click();
    }
    for (const malformed of ['X\u0000junk', 'A|1junk', 'A|-', 'A|1000000000', 'A|' + '0'.repeat(4096)]) {
        post(malformed);
    }
    setTimeout(() => {
        if (failed) return;
        const counter = document.querySelector('.tabular-nums');
        if (!counter || counter.textContent.trim() !== '0') { fail('malformed command changed counter'); return; }
        phase = 'commands';
        next();
    }, 500);
    setTimeout(() => fail('timeout at step ' + index), 15000);
});
</script>
"""


def file_hash(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def load_project(path: Path) -> dict:
    with path.open('rb') as source:
        return tomllib.load(source)


def source_snapshot(project: Path) -> dict[str, str]:
    """Record every local project and source without flattening dependencies."""
    hashes: dict[str, str] = {}

    def visit(path: Path) -> None:
        path = path.resolve(strict=True)
        if str(path) in hashes:
            return
        hashes[str(path)] = file_hash(path)
        data = load_project(path)
        for source in data.get('build', {}).get('sources', []):
            source_path = (path.parent / source).resolve(strict=True)
            hashes[str(source_path)] = file_hash(source_path)
        for dependency in data.get('dependencies', {}).values():
            if isinstance(dependency, dict) and 'path' in dependency:
                visit(path.parent / dependency['path'])

    visit(project)
    return hashes


def toml_value(value) -> str:
    if isinstance(value, str):
        return json.dumps(value, ensure_ascii=False)
    if isinstance(value, bool):
        return 'true' if value else 'false'
    if isinstance(value, (int, float)):
        return repr(value)
    if isinstance(value, list):
        return '[' + ', '.join(toml_value(item) for item in value) + ']'
    if isinstance(value, dict):
        return '{ ' + ', '.join(toml_value(key) + ' = ' + toml_value(item) for key, item in value.items()) + ' }'
    raise ValueError(f'Unsupported manifest value: {type(value).__name__}')


def write_project(path: Path, project: dict) -> None:
    # Inline nested tables retain all dependency fields and avoid third-party TOML packages.
    lines = [f'{toml_value(key)} = {toml_value(value)}' for key, value in project.items() if not isinstance(value, dict)]
    for section, values in project.items():
        if isinstance(values, dict):
            lines.extend(['', '[' + toml_value(section) + ']'])
            lines.extend(f'{toml_value(key)} = {toml_value(value)}' for key, value in values.items())
    path.write_text('\n'.join(lines) + '\n')
    if load_project(path) != project:
        raise ValueError('Temporary manifest did not round-trip exactly')


def prepare(project_path: Path, artifacts: Path) -> Path:
    project = load_project(project_path)
    sources = [(project_path.parent / source).resolve(strict=True) for source in project['build']['sources']]
    assets_path = project_path.parent / 'src/Backend/EmbeddedAssets.fs'
    main_path = project_path.parent / 'src/Backend/Main.fs'
    for required in (assets_path, main_path):
        if sources.count(required.resolve()) != 1:
            raise ValueError(f'Expected exactly one project source for {required}')

    assets = assets_path.read_text()
    literal = re.search(r'(let\s+IndexHtml\s*=\s*""")(.*?)(""")', assets, re.DOTALL)
    if literal is None or literal.group(2).count('</body>') != 1:
        raise ValueError('Expected one IndexHtml literal with one </body>')
    html = literal.group(2).replace('</body>', AUTOMATION + '\n</body>')
    test_assets = artifacts / 'EmbeddedAssets.fs'
    test_assets.write_text(assets[:literal.start(2)] + html + assets[literal.end(2):])

    main = main_path.read_text()
    # Refuse a changed entry point instead of accidentally asserting an unrelated return.
    success = r'(?m)^(?P<indent>[ \t]+)run view EmbeddedAssets\.IndexHtml\n(?P=indent)window <- None\n(?P=indent)0(?=\s*\n)'

    def lifecycle_checks(match: re.Match) -> str:
        indent = match.group('indent')
        lines = [
            'let repeatedChannel = Fidelity.WebKit.Desktop.onMessage view "wren" onMessage',
            'let anotherChannel = Fidelity.WebKit.Desktop.onMessage view "other" onMessage',
            'if repeatedChannel || anotherChannel then',
            '    discard view',
            '    window <- None',
            '    92',
            'else',
            '    run view EmbeddedAssets.IndexHtml',
            '    window <- None',
            '    maximize view',
            '    restore view',
            '    evaluate view "window.wrenDispatch(\'E|999\')"',
            '    close view',
            '    discard view',
            '    discard view',
            '    if total = 1 then 0 else 91',
        ]
        return '\n'.join(indent + line for line in lines)

    test_main, replacements = re.subn(success, lifecycle_checks, main)
    if replacements != 1:
        raise ValueError('Expected one successful run/clear-window/return-0 sequence in Main.fs')
    test_main_path = artifacts / 'Main.fs'
    test_main_path.write_text(test_main)

    replacements = {assets_path.resolve(): test_assets, main_path.resolve(): test_main_path}
    project['build']['sources'] = [str(replacements.get(source, source)) for source in sources]
    project['build']['output'] = str(artifacts / 'WrenNativeUiTest')
    for dependency in project.get('dependencies', {}).values():
        if isinstance(dependency, dict) and 'path' in dependency:
            dependency['path'] = str((project_path.parent / dependency['path']).resolve(strict=True))
    temporary_project = artifacts / 'WrenNativeUiTest.fidproj'
    write_project(temporary_project, project)
    return temporary_project


def terminate_group(process: subprocess.Popen) -> None:
    """Only terminate the process group started by this runner."""
    for action in (signal.SIGTERM, signal.SIGKILL):
        try:
            os.killpg(process.pid, action)
        except ProcessLookupError:
            break
        try:
            process.wait(timeout=3)
            break
        except subprocess.TimeoutExpired:
            continue
    process.wait()


def desktop_environment() -> dict[str, str]:
    environment = os.environ.copy()
    environment.setdefault('XDG_RUNTIME_DIR', f'/run/user/{os.getuid()}')
    if not environment.get('WAYLAND_DISPLAY') and not environment.get('DISPLAY'):
        sockets = sorted(Path(environment['XDG_RUNTIME_DIR']).glob('wayland-*'))
        socket = next((path for path in sockets if path.is_socket()), None)
        if socket is not None:
            environment['WAYLAND_DISPLAY'] = socket.name
    return environment


def own_windows(pid: int, environment: dict[str, str]) -> list[dict]:
    try:
        response = subprocess.run(['hyprctl', '-j', 'clients'], env=environment, capture_output=True, text=True, timeout=1)
        clients = json.loads(response.stdout)
        if not isinstance(clients, list):
            return []
        return [client for client in clients if isinstance(client, dict) and client.get('pid') == pid]
    except (OSError, ValueError, subprocess.TimeoutExpired):
        return []


def compile_project(composer: Path, project: Path, artifacts: Path) -> dict:
    command = ['dotnet', str(composer), 'compile', str(project), '-o', str(artifacts / 'WrenNativeUiTest')]
    with (artifacts / 'build.log').open('w') as log:
        process = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT, start_new_session=True)
        try:
            code = process.wait(timeout=180)
        except subprocess.TimeoutExpired:
            terminate_group(process)
            return {'command': command, 'exit': process.returncode, 'timeout': True}
        except BaseException:
            terminate_group(process)
            raise
    return {'command': command, 'exit': code, 'timeout': False}


def run_application(artifacts: Path, float_window: bool) -> dict:
    environment = desktop_environment()
    observe_geometry = bool(shutil.which('hyprctl') and environment.get('HYPRLAND_INSTANCE_SIGNATURE'))
    if float_window and not observe_geometry:
        raise ValueError('--float-window requires an active Hyprland session and hyprctl')
    floated = False
    geometry = []
    with (artifacts / 'run.log').open('w') as log:
        process = subprocess.Popen([str(artifacts / 'WrenNativeUiTest')], stdout=log, stderr=subprocess.STDOUT,
                                   env=environment, start_new_session=True)
        deadline = time.monotonic() + 30
        try:
            while process.poll() is None and time.monotonic() < deadline:
                if observe_geometry:
                    for client in own_windows(process.pid, environment):
                        if float_window and not floated:
                            if client.get('floating'):
                                floated = True
                            else:
                                address = client.get('address', '')
                                if not re.fullmatch(r'0x[0-9a-fA-F]+', address):
                                    raise ValueError('Hyprland returned an invalid address for the test window')
                                # Current Hyprland uses Lua dispatchers; older releases use
                                # setfloating. The client above is confirmed tiled and ours.
                                dispatcher = f'hl.dsp.window.float({{ window = "address:{address}", action = "toggle" }})'
                                response = subprocess.run(['hyprctl', 'dispatch', dispatcher],
                                                          env=environment, capture_output=True, text=True, timeout=1)
                                if response.returncode != 0:
                                    response = subprocess.run(['hyprctl', 'dispatch', 'setfloating', 'address:' + address],
                                                              env=environment, capture_output=True, text=True, timeout=1)
                                if response.returncode != 0:
                                    raise ValueError('Could not float the test window: ' + (response.stdout + response.stderr).strip())
                                floated = True
                        row = {key: client.get(key) for key in ('size', 'fullscreen', 'fullscreenClient', 'mapped', 'floating')}
                        if not geometry or geometry[-1] != row:
                            geometry.append(row)
                time.sleep(0.05)
            timed_out = process.poll() is None
            if timed_out:
                terminate_group(process)
        except BaseException:
            terminate_group(process)
            raise
    return {'pid': process.pid, 'exit': process.returncode, 'timeout': timed_out,
            'geometry_observed': observe_geometry, 'float_requested': float_window,
            'float_applied': floated, 'geometry': geometry}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--composer', type=Path, default=ROOT.parent / 'Composer/src/bin/Debug/net10.0/Composer.dll',
                        help='Composer DLL to use (defaults to the sibling Debug build)')
    parser.add_argument('--project', type=Path, default=ROOT / 'WrenHello.fidproj', help='WrenHello project to test')
    parser.add_argument('--float-window', action='store_true', help='Float only this test process window on Hyprland to observe maximize/restore geometry')
    arguments = parser.parse_args()
    artifacts = Path(tempfile.mkdtemp(prefix='wren-native-ui-'))
    print(f'Artifacts: {artifacts}', flush=True)
    report: dict = {'passed': False}
    try:
        composer = arguments.composer.resolve(strict=True)
        project = arguments.project.resolve(strict=True)
        snapshot = source_snapshot(project)
        (artifacts / 'source-snapshot.json').write_text(json.dumps(snapshot, indent=2) + '\n')
        report['project'] = str(project)
        report['composer'] = {'path': str(composer), 'sha256': file_hash(composer)}
        temporary_project = prepare(project, artifacts)
        report['build'] = compile_project(composer, temporary_project, artifacts)
        if report['build']['exit'] == 0 and not report['build']['timeout']:
            report['run'] = run_application(artifacts, arguments.float_window)
            report['passed'] = report['run']['exit'] == 0 and not report['run']['timeout']
            if arguments.float_window and not report['run']['float_applied']:
                report['passed'] = False
        changed = [path for path, digest in snapshot.items() if not Path(path).is_file() or file_hash(Path(path)) != digest]
        report['changed_sources_during_run'] = changed
        report['passed'] = report['passed'] and not changed
    except (OSError, ValueError, KeyError) as error:
        report['error'] = str(error)
    (artifacts / 'result.json').write_text(json.dumps(report, indent=2) + '\n')
    print(json.dumps(report, indent=2))
    print(f'{"PASS" if report["passed"] else "FAIL"}: native UI acceptance; artifacts in {artifacts}')
    return 0 if report['passed'] else 1


if __name__ == '__main__':
    sys.exit(main())
