"""Simula o Unity: envia um .jsonl para a API (que tem de estar a correr).

Uso:
    python send_test_session.py sessions/teste_flexao_cotovelo.jsonl --patient P001
"""
import argparse
import json
import os
import urllib.error
import urllib.request


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("file")
    ap.add_argument("--patient", default="P001")
    ap.add_argument("--url", default="http://127.0.0.1:8000")
    args = ap.parse_args()

    with open(args.file, "rb") as f:
        body = f.read()
    req = urllib.request.Request(f"{args.url}/sessions?patient={args.patient}", data=body,
                                 method="POST", headers={"Content-Type": "application/x-ndjson"})
    key = os.environ.get("RM_API_KEY")
    if key:
        req.add_header("X-API-Key", key)
    try:
        with urllib.request.urlopen(req) as resp:
            print(json.dumps(json.loads(resp.read()), ensure_ascii=False, indent=2))
    except urllib.error.HTTPError as e:
        print(f"Erro {e.code}: {e.read().decode()}")


if __name__ == "__main__":
    main()
