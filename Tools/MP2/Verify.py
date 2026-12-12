"""Check four filtered logs. Fail incomplete runs, even if the players quit cleanly."""
import re,sys
from pathlib import Path
def check(folder,protocol):
    errors=[]
    logs=[(folder/f'p{i}.log').read_text(encoding='utf8') for i in range(4)]
    def at(s,k):
        return [dict(re.findall(r'(\w+)=([^ ]+)',l)) for l in s.splitlines() if ' S t=' in l and f' k={k} ' in l]
    ready=re.findall(r' READY id=(\d+) character=(\d+)',logs[0])
    if len(set(a for a,b in ready))!=4 or {b for a,b in ready}!=set('0123'):
        errors.append('roster missing or duplicate selections')
    for i,s in enumerate(logs):
        if ' LEAVE' in s and 'CURSOR request=Locked' in s.split(' LEAVE',1)[1]:
            errors.append(f'p{i} cursor relocked on leave')
        if i and 'TRY occupied=0' in s and 'LOBBY localId=' in s.split('TRY occupied=0',1)[1]:
            if re.search(r'LOBBY localId=\d+ character=0\b',s.split('TRY occupied=0',1)[1]):
                errors.append(f'p{i} duplicate lobby selection')

        tag=f'p{i}'
        for marker in ('PLAY owner=', 'END menu', 'phase=Exploring'):
            if marker not in s: errors.append(f'{tag} missing {marker}')
        if not any('phase=Exploring' in l and f'relay=Established ws={protocol=="WSS"}' in l for l in s.splitlines()):
            errors.append(f'{tag} protocol or Relay mismatch')
        if 'SCENARIO ' in logs[0] and 'Received error message from Relay: not connected' in s:
            errors.append(f'{tag} Relay not connected')
        if 'session was never started' in s:errors.append(f'{tag} session was never started')
        for marker in ('relay=AllocationInvalid','Receive queue is full','NullReferenceException','NetworkVariable is written','[MP1] PROBE'):
            if marker in s:errors.append(f'{tag} {marker}')
        owner=re.search(r' PLAY owner=(\d+)',s)
        if not owner:continue
        if (owner[1],str(i)) not in ready:errors.append(f'{tag} owner/selection mismatch')
        host=at(logs[0],owner[1])
        initial=[r for r in host if float(r['t'])<0]
        end=[r for r in host if 3.6<=float(r['t'])<4.5]
        if not initial or not end:errors.append(f'{tag} incomplete samples');continue
        dz=(float(end[-1]['z'])-float(initial[-1]['z']))*(1 if i else -1)
        ack=int(end[-1]['ack'])-int(initial[-1]['ack'])
        print(tag,'dz',round(dz,3),'ACK+',ack)
        if dz<9.5 or (i and ack<=0):errors.append(f'{tag} movement')
        if not i:continue
        for start,stop,state in ((1,3,'Hold'),(7,9,'Aim')):
            samples=[line for line in logs[0].splitlines() if f' k={owner[1]} ' in line
                     and ' S t=' in line and start<=float(line.split(' S t=')[1].split()[0])<stop]
            if not any(f'1:{state}@' in line and 'pending=False' in line and
                       f'aim={state=="Aim"}' in line for line in samples):
                errors.append(f'{tag} missing {state}')
    if 'SCENARIO ' in logs[0]:
        if 'RELEASE confirmed ready=False' not in logs[1]:errors.append('no confirmed deselection')
        if any('TRY occupied=0' not in s for s in logs[1:]):errors.append('missing contested selection')
        if ' ACTION receive=' not in logs[0] or ' FIRE owner=' not in logs[0]:
            errors.append('missing action timing evidence')
        if 'result=InvalidTick' in logs[0]:errors.append('InvalidTick')
    if 'SCENARIO rejoin' in logs[2]:
        if not all(marker in logs[2] for marker in ['OUTAGE id=', 'state=Reconnecting','REJOIN id=', 'samePlayer=True']):
            errors.append("p2 did not reconnect with stable identity")
        else:
            old=re.search(r'OUTAGE id=(\d+)', logs[2])[1]
            new=re.search(r'REJOIN id=(\d+)', logs[2])[1]
            if new==old:errors.append("p2 no new connection")
            restored=[int(r['ack']) for r in at(logs[0],int(new)) if float(r['t'])>50]
            if not restored or max(restored)==min(restored):errors.append("p2 no ACK after reconnect")
    if 'SCENARIO vary' in logs[2] and not ('SHAPE delay=160' in logs[2] and 'SHAPE delay=8' in logs[2]):
        errors.append('missing network transition')
    if 'SCENARIO soak' in logs[0]:
        for k in range(1,4):
            late=[int(r['ack']) for r in at(logs[0],k) if float(r['t'])>1800]
            if not late or max(late)==min(late):errors.append(f'p{k} no ACK after 30 minutes')
    return errors
if __name__=='__main__':
    result=check(Path(sys.argv[1]),sys.argv[2])
    print('FAIL' if result else 'PASS',*result,sep='\n')
    sys.exit(bool(result))
