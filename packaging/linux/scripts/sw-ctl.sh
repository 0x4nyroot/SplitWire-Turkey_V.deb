#!/usr/bin/env bash
set -euo pipefail

ACTION="${1:-}"
ETC_DIR="/etc/splitwire-turkey"
LOG_DIR="/var/log/splitwire-turkey"

mkdir -p "$ETC_DIR" "$LOG_DIR"

case "$ACTION" in
  singbox-start)
    SRC_JSON="${2:-}"
    if [[ -z "$SRC_JSON" || ! -f "$SRC_JSON" ]]; then
      echo "Hata: Geçerli bir sing-box config dosyası verilmedi." >&2
      exit 1
    fi
    install -m 0600 "$SRC_JSON" "$ETC_DIR/singbox.json"
    systemctl stop splitwire-zapret.service 2>/dev/null || true
    systemctl enable --now splitwire-singbox.service
    ;;

  singbox-stop)
    systemctl disable --now splitwire-singbox.service 2>/dev/null || true
    ;;

  zapret-start)
    SRC_ARGS="${2:-}"
    SRC_HOSTLIST="${3:-}"
    if [[ -z "$SRC_ARGS" || ! -f "$SRC_ARGS" ]]; then
      echo "Hata: Geçerli bir Zapret parametre dosyası verilmedi." >&2
      exit 1
    fi
    if [[ -n "$SRC_HOSTLIST" && -f "$SRC_HOSTLIST" ]]; then
      install -m 0644 "$SRC_HOSTLIST" "$ETC_DIR/discord-hosts.txt"
    fi
    NFQWS_ARGS_VALUE="$(cat "$SRC_ARGS")"
    printf 'NFQWS_ARGS="%s"\n' "$NFQWS_ARGS_VALUE" > "$ETC_DIR/zapret.env"
    chmod 0644 "$ETC_DIR/zapret.env"
    systemctl stop splitwire-singbox.service 2>/dev/null || true
    systemctl enable --now splitwire-zapret.service
    ;;

  zapret-stop)
    systemctl disable --now splitwire-zapret.service 2>/dev/null || true
    /usr/lib/splitwire-turkey/scripts/sw-zapret-nft.sh stop 2>/dev/null || true
    ;;

  *)
    echo "Kullanım: $0 {singbox-start <json>|singbox-stop|zapret-start|zapret-stop}" >&2
    exit 2
    ;;
esac
