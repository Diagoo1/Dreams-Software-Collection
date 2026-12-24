"""Draws the README badges in the colours of Dreams, set in Sidra Pro.

A headless Chrome draws them on a canvas (it shapes the Arabic properly), so the
pictures look the same for every reader. The release number and the download
count come from the GitHub API, and the workflow redraws them by itself.
Standard library only.
"""
import base64
import json
import os
import pathlib
import re
import shutil
import subprocess
import sys
import tempfile
import urllib.request

FONT = pathlib.Path(__file__).with_name('SidraPro-Bold.ttf')
PAGE = pathlib.Path(__file__).with_name('draw.js')
REPO = os.environ.get('GITHUB_REPOSITORY', 'Diagoo1/Dreams-Software-Collection')


def api(path):
    req = urllib.request.Request('https://api.github.com/repos/%s/%s' % (REPO, path),
                                 headers={'Accept': 'application/vnd.github+json', 'User-Agent': 'readme-badges'})
    token = os.environ.get('GITHUB_TOKEN')
    if token:
        req.add_header('Authorization', 'Bearer ' + token)
    with urllib.request.urlopen(req, timeout=30) as res:
        return json.load(res)


def numbers():
    releases = []
    page = 1
    while True:
        batch = api('releases?per_page=100&page=%d' % page)
        releases += batch
        if len(batch) < 100:
            break
        page += 1
    public = [r for r in releases if not r['draft']]
    latest = next((r['tag_name'] for r in public if not r['prerelease']), '-')
    total = sum(a['download_count'] for r in public for a in r['assets'])
    return latest, total


def chrome():
    for name in (os.environ.get('CHROME'), 'google-chrome', 'chromium-browser', 'chromium',
                 r'C:\Program Files\Google\Chrome\Application\chrome.exe'):
        found = name and shutil.which(name)
        if found:
            return found
    raise SystemExit('Chrome was not found')


def draw(out, latest, total):
    data = {'version': latest, 'downloads': '{:,}'.format(total)}
    font = base64.b64encode(FONT.read_bytes()).decode()
    html = ('<!doctype html><meta charset="utf-8">'
            '<style>@font-face{font-family:SidraPro;font-weight:700;src:url(data:font/ttf;base64,%s)}</style>'
            '<body><pre id="out"></pre><script>const DATA=%s;\n%s</script>'
            % (font, json.dumps(data), PAGE.read_text(encoding='utf-8')))
    with tempfile.TemporaryDirectory() as tmp:
        page = pathlib.Path(tmp, 'badges.html')
        page.write_text(html, encoding='utf-8')
        dom = subprocess.run(
            [chrome(), '--headless=new', '--disable-gpu', '--user-data-dir=' + os.path.join(tmp, 'profile'),
             '--virtual-time-budget=10000', '--dump-dom', page.as_uri()],
            check=True, capture_output=True, timeout=120).stdout.decode('utf-8')
    found = re.search(r'<pre id="out">(\{.*?\})</pre>', dom, re.S)
    if not found:
        raise SystemExit('the badges were not drawn')
    os.makedirs(out, exist_ok=True)
    for name, url in json.loads(found.group(1)).items():
        pathlib.Path(out, name + '.png').write_bytes(base64.b64decode(url.split(',', 1)[1]))


if __name__ == '__main__':
    latest_tag, download_total = numbers()
    draw(sys.argv[1], latest_tag, download_total)
    print(latest_tag, download_total)
