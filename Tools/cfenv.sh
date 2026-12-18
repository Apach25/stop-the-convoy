# source this: loads Cloudflare creds from 1Password into env (never printed)
J=$(op item get "Cloudflare Workers AI" --format=json)
export CF_ACC=$(echo "$J" | python3 -c "import sys,json; print([f['value'] for f in json.load(sys.stdin)['fields'] if f['label']=='Имя'][0])")
export CF_TOK=$(echo "$J" | python3 -c "import sys,json; print([f['value'] for f in json.load(sys.stdin)['fields'] if f['label']=='данные для входа'][0])")
unset J
