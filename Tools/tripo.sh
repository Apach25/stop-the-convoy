#!/bin/zsh
# Image -> 3D model with the Tripo API (v3). Usage: Tools/tripo.sh <image> <out.glb> [face_limit]
# The API key is read from ~/.tripo_key (never printed). Prints the task's cost.
set -e
IMG=$1; OUT=$2; FACES=${3:-30000}
K=$(cat ~/.tripo_key); A=https://openapi.tripo3d.ai/v3
TOK=$(curl -s -m 120 -H "Authorization: Bearer $K" -F "file=@$IMG" $A/files | /usr/bin/python3 -c "import sys,json; j=json.load(sys.stdin); print(j['data']['file_token'] if j.get('code')==0 else 'ERR '+str(j)[:300])")
[[ $TOK == ERR* ]] && { echo "upload: $TOK"; exit 1; }
TASK=$(curl -s -m 60 -H "Authorization: Bearer $K" -H "Content-Type: application/json" \
  -d "{\"input\":\"$TOK\",\"model\":\"v3.1-20260211\",\"face_limit\":$FACES,\"texture\":true,\"pbr\":true}" $A/generation/image-to-model \
  | /usr/bin/python3 -c "import sys,json; j=json.load(sys.stdin); print(j['data']['task_id'] if j.get('code')==0 else 'ERR '+str(j)[:300])")
[[ $TASK == ERR* ]] && { echo "create: $TASK"; exit 1; }
echo "task $TASK"
for i in {1..120}; do
  sleep 5
  R=$(curl -s -m 30 -H "Authorization: Bearer $K" $A/tasks/$TASK)
  ST=$(echo "$R" | /usr/bin/python3 -c "import sys,json; print(json.load(sys.stdin)['data']['status'])")
  [[ $ST == success ]] && break
  [[ $ST == failed || $ST == cancelled ]] && { echo "task $ST: $(echo "$R" | cut -c1-300)"; exit 1; }
done
[[ $ST == success ]] || { echo "timeout, status=$ST"; exit 1; }
echo "$R" | /usr/bin/python3 -c "
import sys,json,urllib.request
d=json.load(sys.stdin)['data']; o=d.get('output',{})
print('cost', d.get('cost_amount'), d.get('currency'), 'keys', list(o.keys()))
u=o.get('pbr_model_url') or o.get('model_url') or o.get('pbr_model') or o.get('model')
urllib.request.urlretrieve(u, '$OUT'); print('saved $OUT')
"
