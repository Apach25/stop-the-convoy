#!/usr/bin/env python3
"""Generate an image with Cloudflare Workers AI.
Usage: CF_ACC=.. CF_TOK=.. gen.py <model> <out.png> "<prompt>" [width] [height] [seed]
"""
import base64, json, os, sys, urllib.request, uuid

model, out, prompt = sys.argv[1], sys.argv[2], sys.argv[3]
w = int(sys.argv[4]) if len(sys.argv) > 4 else 1024
h = int(sys.argv[5]) if len(sys.argv) > 5 else 1024
seed = int(sys.argv[6]) if len(sys.argv) > 6 else None
url = f"https://api.cloudflare.com/client/v4/accounts/{os.environ['CF_ACC']}/ai/run/{model}"
headers = {"Authorization": f"Bearer {os.environ['CF_TOK']}"}

if "flux-2" in model:
    # FLUX.2 models take multipart form data
    b = uuid.uuid4().hex
    fields = {"prompt": prompt, "width": str(w), "height": str(h)}
    if seed is not None: fields["seed"] = str(seed)
    body = b""
    for k, v in fields.items():
        body += f"--{b}\r\nContent-Disposition: form-data; name=\"{k}\"\r\n\r\n{v}\r\n".encode()
    body += f"--{b}--\r\n".encode()
    headers["Content-Type"] = f"multipart/form-data; boundary={b}"
else:
    payload = {"prompt": prompt, "width": w, "height": h}
    if "schnell" in model: payload = {"prompt": prompt, "steps": 8}
    if seed is not None: payload["seed"] = seed
    body = json.dumps(payload).encode()
    headers["Content-Type"] = "application/json"

import time
for attempt in range(8):
    req = urllib.request.Request(url, data=body, headers=headers, method="POST")
    try:
        resp = urllib.request.urlopen(req, timeout=240)
        break
    except urllib.error.HTTPError as e:
        msg = e.read()[:300].decode(errors="replace")
        if e.code in (429, 500, 502, 503) and attempt < 7:
            time.sleep(10 + attempt * 10); continue
        print("HTTP", e.code, msg); sys.exit(1)
    except Exception as e:
        if attempt < 7: time.sleep(10); continue
        print("ERR", e); sys.exit(1)
data = resp.read()
if resp.headers.get("Content-Type", "").startswith("image/"):
    open(out, "wb").write(data)
else:
    j = json.loads(data)
    r = j.get("result", j)
    img = r.get("image") if isinstance(r, dict) else None
    if not img:
        print("No image:", str(j)[:500]); sys.exit(1)
    open(out, "wb").write(base64.b64decode(img))
print("ok", out)
