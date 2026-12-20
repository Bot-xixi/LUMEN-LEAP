#!/usr/bin/env python3
"""Tiny dependency-free Chrome DevTools client for verifying the browser preview.

It launches the already-installed Microsoft Edge in headless mode, then uses
Python's stdlib socket/websocket code to drive and screenshot the page. No pip
packages are required.
"""
from __future__ import annotations

import base64
import json
import os
import random
import shutil
import socket
import struct
import subprocess
import tempfile
import time
import urllib.request
from pathlib import Path

EDGE = r"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"


class WebSocket:
    def __init__(self, url: str, timeout: float = 30.0):
        assert url.startswith("ws://")
        rest = url[5:]
        hostport, path = rest.split("/", 1)
        path = "/" + path
        host, port = hostport.split(":")
        self.sock = socket.create_connection((host, int(port)), timeout=timeout)
        self.sock.settimeout(timeout)
        key = base64.b64encode(os.urandom(16)).decode()
        req = (
            f"GET {path} HTTP/1.1\r\nHost: {hostport}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n"
            f"Sec-WebSocket-Key: {key}\r\nSec-WebSocket-Version: 13\r\n\r\n"
        )
        self.sock.sendall(req.encode())
        buf = b""
        while b"\r\n\r\n" not in buf:
            part = self.sock.recv(4096)
            if not part:
                raise RuntimeError("websocket handshake failed")
            buf += part
        header, _, self._buf = buf.partition(b"\r\n\r\n")
        if b" 101 " not in header.split(b"\r\n")[0]:
            raise RuntimeError("websocket upgrade failed: " + header.decode(errors="replace"))

    def _read_exact(self, n: int) -> bytes:
        while len(self._buf) < n:
            part = self.sock.recv(max(65536, n - len(self._buf)))
            if not part:
                raise RuntimeError("websocket closed")
            self._buf += part
        out, self._buf = self._buf[:n], self._buf[n:]
        return out

    def _send_frame(self, opcode: int, payload: bytes):
        head = bytearray([0x80 | opcode])
        n = len(payload)
        if n < 126:
            head.append(0x80 | n)
        elif n < 65536:
            head.append(0x80 | 126); head += struct.pack(">H", n)
        else:
            head.append(0x80 | 127); head += struct.pack(">Q", n)
        mask = os.urandom(4); head += mask
        masked = bytes(b ^ mask[i % 4] for i, b in enumerate(payload))
        self.sock.sendall(bytes(head) + masked)

    def send(self, text: str):
        self._send_frame(0x1, text.encode("utf-8"))

    def recv(self) -> str:
        chunks = []
        while True:
            b1, b2 = self._read_exact(2)
            fin = b1 & 0x80
            opcode = b1 & 0x0F
            masked = b2 & 0x80
            n = b2 & 0x7F
            if n == 126: n = struct.unpack(">H", self._read_exact(2))[0]
            elif n == 127: n = struct.unpack(">Q", self._read_exact(8))[0]
            mask = self._read_exact(4) if masked else None
            payload = self._read_exact(n)
            if mask:
                payload = bytes(b ^ mask[i % 4] for i, b in enumerate(payload))
            if opcode == 0x9:  # ping
                self._send_frame(0xA, payload); continue
            if opcode == 0x8:
                raise RuntimeError("websocket closed by peer")
            if opcode in (0x1, 0x0):
                chunks.append(payload)
                if fin:
                    return b"".join(chunks).decode("utf-8")

    def close(self):
        try: self.sock.close()
        except Exception: pass


class CDP:
    def __init__(self, port: int = 9339, width: int = 1920, height: int = 1080, profile_dir: str | None = None, headless: bool = True):
        self.port = port
        self.width, self.height = width, height
        self.user_dir = profile_dir or tempfile.mkdtemp(prefix="lumen_edge_")
        args = [EDGE, "--no-first-run", "--no-default-browser-check", "--disable-extensions", "--disable-background-networking",
                "--disable-component-update", "--hide-scrollbars", "--autoplay-policy=no-user-gesture-required", "--remote-allow-origins=*",
                f"--remote-debugging-port={port}", f"--user-data-dir={self.user_dir}", f"--window-size={width},{height}"]
        if headless:
            args += ["--headless=new", "--disable-gpu"]
        args += ["about:blank"]
        self.proc = subprocess.Popen(args, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        version = None
        for _ in range(120):
            try:
                version = json.loads(urllib.request.urlopen(f"http://127.0.0.1:{port}/json/version", timeout=1).read())
                break
            except Exception:
                time.sleep(0.25)
        if not version:
            raise RuntimeError("Edge DevTools endpoint did not come up")
        page = None
        for _ in range(40):
            pages = json.loads(urllib.request.urlopen(f"http://127.0.0.1:{port}/json/list", timeout=2).read())
            page = next((p for p in pages if p.get("type") == "page"), None)
            if page: break
            time.sleep(0.2)
        if not page:
            raise RuntimeError("no Edge page target")
        self.ws = WebSocket(page["webSocketDebuggerUrl"])
        self.next_id = 0
        self.events = []
        self.call("Page.enable")
        self.call("Runtime.enable")
        self.call("Log.enable")
        self.call("Emulation.setDeviceMetricsOverride", {"width": width, "height": height, "deviceScaleFactor": 1, "mobile": False})
        self.call("Page.addScriptToEvaluateOnNewDocument", {"source": "window.__errors=[];window.addEventListener('error',e=>window.__errors.push(String(e.message||e.error&&e.error.stack||e)));window.addEventListener('unhandledrejection',e=>window.__errors.push('promise:'+String(e.reason)));(function(){const ce=console.error;console.error=function(){try{window.__errors.push('console:'+Array.from(arguments).map(x=>x&&x.stack?x.stack:String(x)).join(' '));}catch(e){} ce.apply(console,arguments);};})();"})

    def call(self, method: str, params: dict | None = None, timeout: float = 30.0):
        self.next_id += 1
        mid = self.next_id
        self.ws.send(json.dumps({"id": mid, "method": method, "params": params or {}}))
        end = time.time() + timeout
        while time.time() < end:
            msg = json.loads(self.ws.recv())
            if msg.get("id") == mid:
                if "error" in msg:
                    raise RuntimeError(f"CDP {method} failed: {msg['error']}")
                return msg.get("result", {})
            self.events.append(msg)
        raise TimeoutError(method)

    def eval(self, expression: str, await_promise: bool = True, timeout: float = 30.0):
        res = self.call("Runtime.evaluate", {"expression": expression, "returnByValue": True, "awaitPromise": await_promise}, timeout=timeout)
        if "exceptionDetails" in res:
            raise RuntimeError("JS exception: " + json.dumps(res["exceptionDetails"], ensure_ascii=False)[:1200])
        return res.get("result", {}).get("value")

    def navigate(self, url: str, wait: float = 2.0):
        self.call("Page.navigate", {"url": url})
        time.sleep(wait)

    def screenshot(self, path: str | Path):
        res = self.call("Page.captureScreenshot", {"format": "png", "captureBeyondViewport": False, "fromSurface": True})
        Path(path).parent.mkdir(parents=True, exist_ok=True)
        Path(path).write_bytes(base64.b64decode(res["data"]))
        return str(path)

    def mouse(self, x: float, y: float, button: str = "left", click_count: int = 1):
        b = {"left": "left", "right": "right", "middle": "middle"}.get(button, "left")
        self.call("Input.dispatchMouseEvent", {"type": "mouseMoved", "x": x, "y": y})
        self.call("Input.dispatchMouseEvent", {"type": "mousePressed", "x": x, "y": y, "button": b, "buttons": 1 if b == "left" else 2, "clickCount": click_count})
        self.call("Input.dispatchMouseEvent", {"type": "mouseReleased", "x": x, "y": y, "button": b, "buttons": 0, "clickCount": click_count})
        time.sleep(0.08)

    def key(self, key: str, code: str | None = None, vk: int = 0, down: bool = True, modifiers: int = 0):
        # Send keyDown and keyUp as separate helper calls for clarity.
        typ = "keyDown" if down else "keyUp"
        params = {"type": typ, "key": key, "code": code or key, "windowsVirtualKeyCode": vk, "nativeVirtualKeyCode": vk, "modifiers": modifiers}
        if down and len(key) == 1: params["text"] = key
        self.call("Input.dispatchKeyEvent", params)

    def press(self, key: str, code: str | None = None, vk: int = 0, modifiers: int = 0, hold: float = 0.04):
        self.key(key, code, vk, True, modifiers)
        time.sleep(hold)
        self.key(key, code, vk, False, modifiers)

    def errors(self):
        try:
            return self.eval("window.__errors || []") or []
        except Exception:
            return []

    def close(self):
        try: self.ws.close()
        except Exception: pass
        try: self.call("Browser.close")
        except Exception: pass
        time.sleep(0.25)
        try:
            if self.proc.poll() is None:
                subprocess.run(["taskkill", "/F", "/T", "/PID", str(self.proc.pid)], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        except Exception: pass


def file_url(path: str | Path, query: str = "") -> str:
    u = Path(path).resolve().as_uri()
    return u + ("?" + query if query else "")
