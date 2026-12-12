"""Run focused EditMode tests through the existing Editor. Require a clean scene before saving."""
from pathlib import Path
import sys, json, time
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
import verify_campaign_session_recovery as u

def gate():
    for i in range(8):
        try:return save()
        except (TimeoutError,u.URLError,json.JSONDecodeError):
            if i==7: raise
            time.sleep(2)

def save():
    u.wait_for_import()
    u.check_stable_editor()
    if Path(u.skill('project_get_info')['projectPath']).resolve() not in [u.PROJECT,u.PROJECT/'Assets']:
        raise RuntimeError('Wrong project')
    scenes=u.skill('scene_get_loaded')['scenes']
    if any(s['isDirty'] and s['path'] for s in scenes):
        raise RuntimeError('Dirty authored scene')
    if not u.skill('editor_execute_menu',menuPath='File/Save Project')['executed']:
        raise RuntimeError('Save failed')
    print('Save Gate', u.skill('scene_get_loaded')['scenes'],flush=True)
    if any(s['isDirty'] and s['path'] for s in u.skill('scene_get_loaded')['scenes']):
        raise RuntimeError('Scene became dirty')

def main():
    gate()
    try:
        try:u.skill('asset_refresh')
        except u.HTTPError as e:
            if e.code!=503:raise
        u.wait_for_import()
        for retry in range(10):
            try:
                console=u.skill('debug_get_errors')
                break
            except (TimeoutError,u.URLError,json.JSONDecodeError):
                if retry==9:raise
                time.sleep(3)
        errors=[e['message'] for e in console['logs'] if 'error CS' in e['message']]
        if errors:raise RuntimeError(errors[:6])
        job=u.skill("test_run_by_name",testName=sys.argv[2] if len(sys.argv)>2 else "FPS.Tests.MultiplayerRegressionTests",testMode="EditMode")["jobId"]
        print(job,flush=True)
        for _ in range(360):
            time.sleep(2)
            try:r=u.skill('test_get_result',jobId=job)
            except (u.URLError,TimeoutError,json.JSONDecodeError):continue
            if r['status'] in ('queued','running','pending'):continue
            path=u.PROJECT/'Reports'/'MP2'/'Regression'/(sys.argv[1]+'.json')
            path.parent.mkdir(parents=True,exist_ok=True)
            path.write_text(json.dumps(r,indent=2,ensure_ascii=False),encoding='utf8')
            print(str(r)[:1200],flush=True)
            if r['status']!='completed' or not r.get('totalTests') or r['totalTests']!=r.get('passedTests'):sys.exit(1)
            return
        raise TimeoutError(job)
    finally:gate()
if __name__=='__main__':main()
