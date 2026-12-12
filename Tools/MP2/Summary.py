"""Create the MP2 run summary from saved, filtered logs, including incomplete attempts."""
from pathlib import Path
from contextlib import redirect_stdout
from io import StringIO
import csv
import json
import re
from Verify import check

root = Path(__file__).resolve().parents[2] / 'Reports/MP2/Internet'

def summarize(folder):
    logs = [(folder / f'p{i}.log').read_text(encoding='utf8') for i in range(4)]
    host = logs[0]
    merged = '\n'.join(logs)
    def first(pattern, default=''):
        match = re.search(pattern, host)
        return match[1] if match else default
    protocol = first(r'requested=(DTLS|WSS)')
    with redirect_stdout(StringIO()) as capture:
        failures = check(folder, protocol)
    samples = re.findall(r'p([123]) dz ([\d.-]+) ACK\+ (-?\d+)', capture.getvalue())
    distances = [float(d) for _,d,_ in samples]
    ack = [int(a) for _,_,a in samples]
    actions = re.findall(r' FIRE owner=\d+ result=(\w+)', host)
    metadata = folder / 'run.json'
    burst = metadata.exists() and json.loads(metadata.read_text(encoding='utf8'))['burst']
    return [
        folder.name,first(r'SOURCE hash=([A-F0-9]+)')[:12], protocol, first(r'mode=(\d)'),
        'burst' if burst else first(r'SCENARIO (\w+)','standard'), len(distances),
        min(distances,default=''),max(distances,default=''),min(ack,default=''),
        len(actions),actions.count('InvalidTick'),actions.count('None'),
        merged.count('Received error message from Relay'),merged.count('session was never started'),
        merged.count('END menu lock=None visible=True'),merged.count("samePlayer=True"),
        ' | '.join(failures)
    ]

if __name__ == '__main__':
    with (root / 'runs.csv').open('w',encoding='utf8',newline='') as f:
        writer = csv.writer(f)
        writer.writerow('run sha12 protocol mode scenario clients min_m max_m min_ack actions invalid_tick accepted relay_errors no_session menus restored failed_checks'.split())
        for folder in sorted(root.iterdir()):
            if folder.is_dir() and all((folder / f'p{i}.log').is_file() for i in range(4)):
                writer.writerow(summarize(folder))
