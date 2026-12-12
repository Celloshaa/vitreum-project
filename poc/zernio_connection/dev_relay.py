"""Development-only TCP relay for the Zernio Cloudflare Tunnel.

Listens on 127.0.0.1:17844 and opens Cloudflare edge TCP/7844 through the
already-running local Xray SOCKS5 listener at 127.0.0.1:10809.

This is local test scaffolding only. It is not production architecture and must
never reconfigure or replace the Developer runner's own tunnel/Xray lifecycle.
"""

from __future__ import annotations

import itertools
import socket
import struct
import threading

LISTEN = ("127.0.0.1", 17844)
SOCKS = ("127.0.0.1", 10809)
EDGES = (
    ("198.41.192.57", 7844),
    ("198.41.200.113", 7844),
    ("198.41.192.7", 7844),
    ("198.41.200.33", 7844),
)
_counter = itertools.count()


def _recv_exact(sock: socket.socket, size: int) -> bytes:
    data = b""
    while len(data) < size:
        chunk = sock.recv(size - len(data))
        if not chunk:
            raise ConnectionError("unexpected eof")
        data += chunk
    return data


def _socks_connect(target: tuple[str, int]) -> socket.socket:
    sock = socket.create_connection(SOCKS, 10)
    sock.settimeout(15)
    sock.sendall(b"\x05\x01\x00")
    if _recv_exact(sock, 2) != b"\x05\x00":
        raise ConnectionError("socks greeting failed")
    sock.sendall(
        b"\x05\x01\x00\x01"
        + socket.inet_aton(target[0])
        + struct.pack("!H", target[1])
    )
    header = _recv_exact(sock, 4)
    if header[1] != 0:
        raise ConnectionError(f"socks connect failed: {header[1]}")
    if header[3] == 1:
        _recv_exact(sock, 4)
    elif header[3] == 3:
        _recv_exact(sock, _recv_exact(sock, 1)[0])
    elif header[3] == 4:
        _recv_exact(sock, 16)
    _recv_exact(sock, 2)
    sock.settimeout(None)
    return sock


def _pipe(source: socket.socket, destination: socket.socket) -> None:
    try:
        while True:
            data = source.recv(65536)
            if not data:
                break
            destination.sendall(data)
    except Exception:
        pass
    finally:
        try:
            destination.shutdown(socket.SHUT_WR)
        except Exception:
            pass


def _handle(client: socket.socket) -> None:
    upstream: socket.socket | None = None
    try:
        target = EDGES[next(_counter) % len(EDGES)]
        upstream = _socks_connect(target)
        left = threading.Thread(target=_pipe, args=(client, upstream), daemon=True)
        right = threading.Thread(target=_pipe, args=(upstream, client), daemon=True)
        left.start()
        right.start()
        left.join()
        right.join()
    except Exception as exc:
        print("RELAY_CONN_ERROR", type(exc).__name__, flush=True)
    finally:
        for sock in (client, upstream):
            if sock is not None:
                try:
                    sock.close()
                except Exception:
                    pass


def main() -> None:
    server = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    server.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    server.bind(LISTEN)
    server.listen(64)
    print("RELAY_READY 127.0.0.1:17844", flush=True)
    while True:
        client, _ = server.accept()
        threading.Thread(target=_handle, args=(client,), daemon=True).start()


if __name__ == "__main__":
    main()
