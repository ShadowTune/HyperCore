#!/usr/bin/env python3
"""Measures how long a queue of images takes with different numbers of workers. Standard library only."""
import argparse, json, os, secrets, struct, subprocess, sys, time, urllib.error, urllib.request, zlib
from pathlib import Path

WORKER = Path(__file__).resolve().parent.parent / "worker" / "build" / "hypercore-worker"


def test_image(width=1920, height=1080):
    """A Full HD PNG, so that there is real decoding, processing and encoding to do."""
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    rows = b"".join(
        b"\0" + bytes(v for x in range(width) for v in ((x * 3 + y) % 256, (x ^ y) % 256, (x + y * 2) % 256))
        for y in range(height))
    header = struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(rows)) + chunk(b"IEND", b"")


def request(url, body=None, content_type=None, token=None):
    headers = {}
    if content_type:
        headers["Content-Type"] = content_type
    if token:
        headers["Authorization"] = f"Bearer {token}"
    try:
        with urllib.request.urlopen(urllib.request.Request(url, data=body, headers=headers)) as response:
            text = response.read()
    except urllib.error.HTTPError as error:
        sys.exit(f"{url} answered {error.code}: {error.read().decode(errors='replace')}")
    except urllib.error.URLError as error:
        sys.exit(f"Cannot reach {url}: {error.reason}. Is the API running?")
    return json.loads(text) if text else None


def upload(server, token, operation, image, count):
    boundary = secrets.token_hex(16)
    parts = [f'--{boundary}\r\nContent-Disposition: form-data; name="operation"\r\n\r\n{operation}\r\n'.encode()]
    for i in range(count):
        parts.append((f'--{boundary}\r\nContent-Disposition: form-data; name="images"; filename="{i}.png"\r\n'
                      "Content-Type: image/png\r\n\r\n").encode() + image + b"\r\n")
    parts.append(f"--{boundary}--\r\n".encode())
    return request(f"{server}/batches", b"".join(parts), f"multipart/form-data; boundary={boundary}", token)["id"]


def progress(server, token, batches):
    all_progress = [request(f"{server}/batches/{b}", token=token)["progress"] for b in batches]
    return sum(p["succeeded"] for p in all_progress), sum(p["failed"] for p in all_progress)


def measure(args, token, image, count):
    batches = [upload(args.server, token, args.operation, image, 20) for _ in range(args.batches)]
    total = 20 * args.batches
    time.sleep(2)
    if progress(args.server, token, batches) != (0, 0):
        sys.exit("Jobs ran before the benchmark started a worker. Stop all workers first: pkill -f hypercore-worker")

    environment = dict(os.environ, HYPERCORE_SERVER=args.server)
    environment.pop("HYPERCORE_TEST_DELAY_SECONDS", None)   # never benchmark the artificial delay
    started = time.monotonic()
    workers = [subprocess.Popen([WORKER], env=environment, stdout=subprocess.DEVNULL) for _ in range(count)]
    try:
        while True:
            succeeded, failed = progress(args.server, token, batches)
            if succeeded + failed == total:
                break
            if time.monotonic() - started > 600 or any(w.poll() is not None for w in workers):
                sys.exit("A worker stopped, or the run took more than 10 minutes.")
            time.sleep(0.1)
        seconds = time.monotonic() - started
    finally:
        for worker in workers:
            worker.terminate()
        for worker in workers:
            worker.wait()
    if failed:
        sys.exit(f"{failed} jobs failed, so this run does not count.")
    return total, seconds


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--server", default="http://127.0.0.1:5080")
    parser.add_argument("--workers", type=int, nargs="+", default=[1, 2, 4])
    parser.add_argument("--batches", type=int, default=5, choices=range(1, 6), help="batches of 20 images per run")
    parser.add_argument("--operation", default="blur", choices=["grayscale", "blur", "edges", "thumbnail"])
    args = parser.parse_args()
    if "HYPERCORE_WORKER_KEY" not in os.environ:
        sys.exit("Set HYPERCORE_WORKER_KEY first.")
    if not WORKER.exists():
        sys.exit("Build the worker first: cmake -S worker -B worker/build && cmake --build worker/build")

    account = json.dumps({"username": f"bench_{secrets.token_hex(4)}", "password": secrets.token_hex(12)}).encode()
    request(f"{args.server}/auth/register", account, "application/json")
    token = request(f"{args.server}/auth/login", account, "application/json")["accessToken"]
    image = test_image()

    print(f"CPU cores: {os.cpu_count()}, operation: {args.operation}, {20 * args.batches} images of 1920x1080\n")
    print(f"{'workers':>7}  {'seconds':>7}  {'images/s':>8}  {'speedup':>7}")
    first = None
    for count in args.workers:
        total, seconds = measure(args, token, image, count)
        rate = total / seconds
        first = first or rate
        print(f"{count:>7}  {seconds:>7.1f}  {rate:>8.1f}  {rate / first:>6.2f}x", flush=True)


if __name__ == "__main__":
    main()
