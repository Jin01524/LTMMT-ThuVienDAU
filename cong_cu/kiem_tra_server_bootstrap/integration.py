"""Run bootstrap checks on a new disposable mysqld data directory, never the installed service."""
from pathlib import Path
import json, socket, subprocess, sys, time

root = Path(__file__).resolve().parents[2]
work = root / '.tooling' / ('server-bootstrap-' + str(time.time_ns()))
data = work / 'mysql-data'
data.mkdir(parents=True)
with_ui = '--with-ui' in sys.argv[1:]
arguments = [arg for arg in sys.argv[1:] if arg != '--with-ui']
mysqlbin = Path(arguments[0]) if arguments else Path('C:/Program Files/MySQL/MySQL Server 8.0/bin')
flags = subprocess.CREATE_NO_WINDOW if sys.platform == 'win32' else 0
with socket.socket() as s:
    s.bind(('127.0.0.1', 0)); port = s.getsockname()[1]

def run(args, **kw):
    return subprocess.run(list(map(str, args)), creationflags=flags, capture_output=True, **kw)

process = None
try:
    init = run([mysqlbin/'mysqld.exe', '--no-defaults', '--initialize-insecure', f'--datadir={data}'])
    assert init.returncode == 0, init.stderr.decode(errors='replace')
    process = subprocess.Popen([str(mysqlbin/'mysqld.exe'), '--no-defaults', f'--datadir={data}', f'--port={port}', '--bind-address=127.0.0.1', '--mysqlx=OFF', f'--log-error={work}/mysql.log'], creationflags=flags)
    args = [mysqlbin/'mysqladmin.exe', '--no-defaults', '--protocol=TCP', '-h127.0.0.1', f'-P{port}', '-uroot']
    for _ in range(120):
        if run(args + ['ping']).returncode == 0: break
        if process.poll() is not None: raise RuntimeError((work/'mysql.log').read_text(errors='replace'))
        time.sleep(.25)
    else: raise RuntimeError('MySQL fixture startup timeout')
    result = run(['dotnet', 'run', '--project', root/'cong_cu/kiem_tra_server_bootstrap', '-c', 'Release', '--', str(port)], cwd=root)
    text = result.stdout.decode('utf-8', errors='replace') + result.stderr.decode('utf-8', errors='replace')
    print(text, end='')
    (work/'result.txt').write_text(text, encoding='utf-8')
    (work/'result.json').write_text(json.dumps({'port': port, 'exit_code': result.returncode, 'work': str(work)}, indent=2), encoding='utf-8')
    if result.returncode: raise SystemExit(result.returncode)
    if with_ui:
        ui = run(['dotnet', 'run', '--project', root/'cong_cu/kiem_tra_server_launcher', '-c', 'Release', '--', str(port)], cwd=root, timeout=180)
        ui_text = ui.stdout.decode('utf-8', errors='replace') + ui.stderr.decode('utf-8', errors='replace')
        print(ui_text, end='')
        (work/'ui-result.txt').write_text(ui_text, encoding='utf-8')
        if ui.returncode: raise SystemExit(ui.returncode)
finally:
    if process is not None and process.poll() is None:
        run(args + ['shutdown'])
        try: process.wait(timeout=20)
        except subprocess.TimeoutExpired: process.kill(); process.wait()
