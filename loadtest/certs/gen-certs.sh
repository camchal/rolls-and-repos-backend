#!/usr/bin/env bash
# Generates a throwaway local CA and an api.github.com server cert so the app
# trusts the mock over TLS. Idempotent. Nothing here is a real secret — the CA
# is only trusted inside the load-test Docker network. Keys are gitignored.
set -euo pipefail
cd "$(dirname "$0")"

if [[ -f ca.pem && -f server.crt && -f server.key ]]; then
  echo "certs already present — skipping (run 'npm run clean' to regenerate)."
  exit 0
fi

echo "generating local CA + api.github.com server cert…"

# 1. Local CA
openssl req -x509 -newkey rsa:2048 -nodes \
  -keyout ca.key -out ca.pem -days 3650 \
  -subj "/CN=Rolls-and-Repos LoadTest Local CA" >/dev/null 2>&1

# 2. Server key + CSR for api.github.com
openssl req -newkey rsa:2048 -nodes \
  -keyout server.key -out server.csr \
  -subj "/CN=api.github.com" >/dev/null 2>&1

# 3. Sign the server cert with the CA, with the SAN the .NET client requires
openssl x509 -req -in server.csr -CA ca.pem -CAkey ca.key -CAcreateserial \
  -out server.crt -days 3650 \
  -extfile <(printf "subjectAltName=DNS:api.github.com\nbasicConstraints=CA:FALSE\nkeyUsage=digitalSignature,keyEncipherment\nextendedKeyUsage=serverAuth") \
  >/dev/null 2>&1

rm -f server.csr ca.srl ca.key
echo "done → ca.pem, server.crt, server.key"
