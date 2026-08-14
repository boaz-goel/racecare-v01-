import http.server
import json
import os
import socketserver
import sys
import threading
from pathlib import Path

BASE_DIR = Path(__file__).resolve().parent
os.chdir(BASE_DIR)
DATA_DIR = BASE_DIR / "data"
DATA_DIR.mkdir(exist_ok=True)
ANSWERS_FILE = DATA_DIR / "answers.json"
if not ANSWERS_FILE.exists():
    ANSWERS_FILE.write_text("{}", encoding="utf-8")

LOCK = threading.Lock()
PAGE = "lanra-master-questionnaire.html"


class Handler(http.server.SimpleHTTPRequestHandler):
    def _json(self, code=200):
        self.send_response(code)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Access-Control-Allow-Origin", "*")
        self.send_header("Cache-Control", "no-store")
        self.end_headers()

    def do_OPTIONS(self):
        self._json(204)

    def do_GET(self):
        if self.path == "/api/answers":
            with LOCK:
                data = ANSWERS_FILE.read_text(encoding="utf-8")
            self._json()
            self.wfile.write(data.encode("utf-8"))
            return
        if self.path in ("/", ""):
            self.path = "/" + PAGE
        return super().do_GET()

    def do_POST(self):
        if self.path == "/api/save":
            length = int(self.headers.get("Content-Length", 0))
            body = self.rfile.read(length)
            try:
                incoming = json.loads(body.decode("utf-8"))
            except Exception:
                self._json(400)
                self.wfile.write(json.dumps({"ok": False, "error": "bad json"}).encode())
                return
            with LOCK:
                ANSWERS_FILE.write_text(
                    json.dumps(incoming, ensure_ascii=False, indent=2), encoding="utf-8"
                )
            self._json()
            self.wfile.write(json.dumps({"ok": True}).encode("utf-8"))
            return
        self._json(404)
        self.wfile.write(json.dumps({"ok": False, "error": "not found"}).encode())

    def log_message(self, format, *args):
        pass


if __name__ == "__main__":
    port = int(sys.argv[1]) if len(sys.argv) > 1 else 8791
    with socketserver.ThreadingTCPServer(("0.0.0.0", port), Handler) as httpd:
        httpd.serve_forever()
