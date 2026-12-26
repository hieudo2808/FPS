"""Lọc log từ bản sao thử nghiệm, giữ số dòng gốc. Không sao chép mã phòng."""
import csv, os, re, statistics, sys
from pathlib import Path
root=Path(os.environ.get("MP2_QA_ROOT",Path(os.environ["TEMP"])/"OP-MP2-Internet-qa"))
out=Path(__file__).resolve().parents[2]/"Reports/MP2/Internet"
out.mkdir(exist_ok=True,parents=True)
def clean(s):
    if any(t in s.lower() for t in ["token","joincode","allocationid","authorization","password","secret"]):return
    if s.startswith("[MP1] "):
        return s[:1250] if "NV class=" in s else s[:700]
    if s.startswith(("[ServicesCore]: System.NullReferenceException","  at Unity.Services.Multiplayer.NetworkManagerSession.","Receive queue is full","Transport failure!","[Relay] Transport failure","NetworkVariable is written","Received error message from Relay","NullReferenceException","  at FPS.CampaignHUD","  at FPS.CampaignHud","  at FPS.CampaignReader","  at FPS.CampaignTerminalFocus","  at FPS.Hud","[Services] The session was never started")):return s[:350]
    if "session was never started" in s:return "session was never started"
def num(x):return float(x["t"])
def parse(file):
    lines=file.read_text(encoding="utf-8",errors="replace").splitlines()
    return [dict(re.findall(r"(\w+)=([^ ]+)",s),line=i) for i,s in enumerate(lines,1) if "[MP1]" in s and (" S t=" in s or " relay=" in s)]
for run in sys.argv[1:]:
    if not re.fullmatch("[a-z][a-z0-9]+",run):raise ValueError(run)
    dest=out/run
    dest.mkdir(exist_ok=True)
    for i in range(4):
        path=root/run/f"p{i}.log"
        with (dest/path.name).open("w",encoding="utf-8") as f:
            for j,s in enumerate(path.read_text(encoding="utf-8",errors="replace").splitlines(),1):
                val=clean(s)
                if val:print(j,val,file=f)
with (out/"metrics.csv").open("w",encoding="utf-8",newline="") as f:
    wr=csv.writer(f)
    wr.writerow("run id median_RTT_ms samples host_z0 host_z_end local_max_abs_dz snap_delta t1_host t2_host ack1 ack2 rx_delta ahead_of_old_window behind_old_window host_evidence_lines".split())
    for dest in sorted(p for p in out.iterdir() if p.is_dir() and (p/"p3.log").exists()):
        logs=[parse(dest/f"p{i}.log") for i in range(4)]
        for i,log in enumerate(logs):
            rtt=[int(s["rtt"]) for s in log if s.get("phase")=="Exploring" and s["relay"]=="Established" and int(s["rtt"])>0]
            owner=re.search(r" PLAY owner=(\d+)",(dest/f'p{i}.log').read_text(encoding='utf8'))
            if not owner:continue
            host=[s for s in logs[0] if s.get('k')==owner[1]]
            local=[s for s in log if s.get('k')==owner[1]]
            if not host or not local or num(host[-1])<4 or num(local[-1])<4:continue
            if not any(num(s)<0 for s in host) or not any(num(s)<0 for s in local):continue
            begin=[s for s in host if num(s)<0][-1]
            a=next(s for s in host if num(s)>=0)
            b=min(host,key=lambda s:abs(num(s)-3.66))
            pre=[s for s in local if num(s)<0][-1]
            moves=[s for s in local if 0<=num(s)<=3.9]
            if not moves:continue
            peak=max(abs(float(s["z"])-float(pre["z"])) for s in moves)
            wr.writerow([dest.name,i,statistics.median(rtt) if rtt else "-",len(rtt),begin['z'],b['z'],round(peak,3),int(moves[-1]["snap"])-int(pre["snap"]),a['t'],b['t'],a['ack'],b['ack'],*[int(b[k])-int(a[k]) for k in ("rx","early","late")],f"{begin['line']}/{a['line']}/{b['line']}"])
