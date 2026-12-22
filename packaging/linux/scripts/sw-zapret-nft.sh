#!/usr/bin/env bash
set -euo pipefail

ACTION="${1:-}"
TABLE_NAME="splitwire"

case "$ACTION" in
  start)
    nft delete table inet "$TABLE_NAME" 2>/dev/null || true
    nft -f - <<EOF
table inet $TABLE_NAME {
    chain output {
        type filter hook output priority mangle; policy accept;
        meta mark & 0x40000000 != 0 return
        tcp dport { 80, 443 } ct original packets 1-6 queue num 200 bypass
        udp dport { 443, 50000-65535 } ct original packets 1-6 queue num 200 bypass
    }
}
EOF
    ;;

  stop)
    nft delete table inet "$TABLE_NAME" 2>/dev/null || true
    ;;

  *)
    echo "Kullanım: $0 {start|stop}" >&2
    exit 2
    ;;
esac
