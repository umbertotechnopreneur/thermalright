import json
import os
import time
from urllib.error import HTTPError
from urllib.request import Request, urlopen

repo = os.environ['GITHUB_REPOSITORY']
run_id = int(os.environ['GITHUB_RUN_ID'])
token = os.environ['GH_TOKEN']
root = f'https://api.github.com/repos/{repo}'
headers = {'Authorization': f'Bearer {token}', 'Accept': 'application/vnd.github+json', 'X-GitHub-Api-Version': '2022-11-28'}


def api(path, method='GET'):
    with urlopen(Request(root + path, headers=headers, method=method), timeout=30) as response:
        return json.load(response) if method == 'GET' else None


def pages(path, key):
    page = 1
    while True:
        data = api(f'{path}{"&" if "?" in path else "?"}per_page=100&page={page}')[key]
        yield from data
        if len(data) < 100:
            return
        page += 1


current = api(f'/actions/runs/{run_id}')
workflow_id = current['workflow_id']
artifacts = list(pages('/actions/artifacts', 'artifacts'))
if not any(not a['expired'] and (a.get('workflow_run') or {}).get('id') == run_id for a in artifacts):
    raise RuntimeError('No current-run artifact found; refusing cleanup')


def superseded():
    for run in pages(f'/actions/workflows/{workflow_id}/runs', 'workflow_runs'):
        if run['id'] > run_id and (run['status'] != 'completed' or run['conclusion'] == 'success'):
            return True
    return False


if superseded():
    print('A newer active or successful run exists; skipping cleanup.')
    raise SystemExit(0)

runs = {}
for artifact in artifacts:
    producer = (artifact.get('workflow_run') or {}).get('id')
    if artifact['expired'] or not producer or producer >= run_id:
        continue
    if producer not in runs:
        try:
            runs[producer] = api(f'/actions/runs/{producer}')
        except HTTPError as error:
            if error.code != 404:
                raise
            runs[producer] = None
    run = runs[producer]
    if not run or run['workflow_id'] != workflow_id or run['status'] != 'completed':
        continue
    if superseded():
        print('A newer run appeared; stopping cleanup.')
        break
    try:
        api(f'/actions/artifacts/{artifact["id"]}', 'DELETE')
    except HTTPError as error:
        if error.code not in (404, 410):
            raise
    print(f'Deleted older artifact {artifact["id"]} from run {producer}')
    time.sleep(1.1)
