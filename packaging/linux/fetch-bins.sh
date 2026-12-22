#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
BIN_DIR="$ROOT_DIR/packaging/linux/bin"
TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

mkdir -p "$BIN_DIR"

get_latest_url() {
  local repo="$1"
  local pattern="$2"
  curl -fsSL "https://api.github.com/repos/${repo}/releases/latest" \
    | grep -Eo '"browser_download_url":[[:space:]]*"[^"]+"' \
    | cut -d'"' -f4 \
    | grep -E "$pattern" \
    | head -n 1
}

echo "==> [1/3] sing-box (SagerNet/sing-box) indiriliyor..."
SINGBOX_URL="$(get_latest_url "SagerNet/sing-box" "linux-amd64\.tar\.gz$")"
curl -fsSL "$SINGBOX_URL" -o "$TMP_DIR/singbox.tar.gz"
tar -xzf "$TMP_DIR/singbox.tar.gz" -C "$TMP_DIR"
find "$TMP_DIR" -type f -name "sing-box" -exec install -m 0755 {} "$BIN_DIR/sing-box" \;

echo "==> [2/3] wgcf (ViRb3/wgcf) indiriliyor..."
WGCF_URL="$(get_latest_url "ViRb3/wgcf" "wgcf_.*_linux_amd64$")"
curl -fsSL "$WGCF_URL" -o "$BIN_DIR/wgcf"
chmod 0755 "$BIN_DIR/wgcf"

echo "==> [3/3] nfqws (bol-van/zapret) indiriliyor..."
ZAPRET_URL="$(get_latest_url "bol-van/zapret" "zapret-v[0-9.]+\.tar\.gz$")"
curl -fsSL "$ZAPRET_URL" -o "$TMP_DIR/zapret.tar.gz"
tar -xzf "$TMP_DIR/zapret.tar.gz" -C "$TMP_DIR"
NFQWS_BIN="$(find "$TMP_DIR" -type f -path "*/binaries/linux-x86_64/nfqws" | head -n 1)"
if [[ -z "$NFQWS_BIN" ]]; then
  NFQWS_BIN="$(find "$TMP_DIR" -type f -name "nfqws" | head -n 1)"
fi
install -m 0755 "$NFQWS_BIN" "$BIN_DIR/nfqws"

echo "==> Tamamlandı! İndirilen binary'ler:"
ls -lh "$BIN_DIR/sing-box" "$BIN_DIR/wgcf" "$BIN_DIR/nfqws"
