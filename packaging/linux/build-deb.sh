#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
VERSION="${1:-1.6.0}"
ARCH="amd64"
PKG_NAME="splitwire-turkey_${VERSION}_${ARCH}"
DIST_DIR="$ROOT_DIR/dist"
STAGE_DIR="$DIST_DIR/$PKG_NAME"
PUBLISH_DIR="$DIST_DIR/publish-linux-x64"

echo "==> [1/4] Avalonia Linux uygulaması derleniyor (self-contained linux-x64)..."
rm -rf "$STAGE_DIR" "$PUBLISH_DIR"
dotnet publish "$ROOT_DIR/src/SplitWireTurkey.Linux/SplitWireTurkey.Linux.csproj" \
  -c Release \
  -r linux-x64 \
  --self-contained true \
  -p:Version="$VERSION" \
  -o "$PUBLISH_DIR"

echo "==> [2/4] FHS paket dizin yapısı hazırlanıyor..."
mkdir -p \
  "$STAGE_DIR/DEBIAN" \
  "$STAGE_DIR/etc/systemd/system" \
  "$STAGE_DIR/usr/bin" \
  "$STAGE_DIR/usr/lib/splitwire-turkey/bin" \
  "$STAGE_DIR/usr/lib/splitwire-turkey/scripts" \
  "$STAGE_DIR/usr/share/applications" \
  "$STAGE_DIR/usr/share/icons/hicolor/128x128/apps" \
  "$STAGE_DIR/usr/share/polkit-1/actions"

cp -a "$PUBLISH_DIR/." "$STAGE_DIR/usr/lib/splitwire-turkey/"
ln -sf "/usr/lib/splitwire-turkey/SplitWireTurkey.Linux" "$STAGE_DIR/usr/bin/splitwire-turkey"

cp "$ROOT_DIR/packaging/linux/systemd/splitwire-singbox.service" "$STAGE_DIR/etc/systemd/system/"
cp "$ROOT_DIR/packaging/linux/systemd/splitwire-zapret.service" "$STAGE_DIR/etc/systemd/system/"
cp "$ROOT_DIR/packaging/linux/polkit/com.splitwire.turkey.policy" "$STAGE_DIR/usr/share/polkit-1/actions/"
cp "$ROOT_DIR/packaging/linux/scripts/sw-ctl.sh" "$STAGE_DIR/usr/lib/splitwire-turkey/scripts/"
cp "$ROOT_DIR/packaging/linux/scripts/sw-zapret-nft.sh" "$STAGE_DIR/usr/lib/splitwire-turkey/scripts/"
chmod 0755 "$STAGE_DIR/usr/lib/splitwire-turkey/scripts/"*.sh

cp "$ROOT_DIR/packaging/linux/deb/splitwire-turkey.desktop" "$STAGE_DIR/usr/share/applications/"
if [ -f "$ROOT_DIR/src/SplitWireTurkey/Resources/splitwire-logo-128.png" ]; then
  cp "$ROOT_DIR/src/SplitWireTurkey/Resources/splitwire-logo-128.png" \
    "$STAGE_DIR/usr/share/icons/hicolor/128x128/apps/splitwire-turkey.png"
fi

echo "==> [3/4] Harici ağ binary'leri kontrol ediliyor (sing-box, wgcf, nfqws)..."
for bin in sing-box wgcf nfqws; do
  if [ -f "$ROOT_DIR/packaging/linux/bin/$bin" ]; then
    cp "$ROOT_DIR/packaging/linux/bin/$bin" "$STAGE_DIR/usr/lib/splitwire-turkey/bin/$bin"
    chmod 0755 "$STAGE_DIR/usr/lib/splitwire-turkey/bin/$bin"
    echo "    + Eklendi: $bin"
  else
    echo "    ! Uyarı: packaging/linux/bin/$bin bulunamadı (paket içine gömülmedi)"
  fi
done

sed "s/^Version:.*/Version: ${VERSION}/" "$ROOT_DIR/packaging/linux/deb/control" > "$STAGE_DIR/DEBIAN/control"
cp "$ROOT_DIR/packaging/linux/deb/postinst" "$STAGE_DIR/DEBIAN/postinst"
cp "$ROOT_DIR/packaging/linux/deb/prerm" "$STAGE_DIR/DEBIAN/prerm"
cp "$ROOT_DIR/packaging/linux/deb/postrm" "$STAGE_DIR/DEBIAN/postrm"
chmod 0755 "$STAGE_DIR/DEBIAN/postinst" "$STAGE_DIR/DEBIAN/prerm" "$STAGE_DIR/DEBIAN/postrm"

echo "==> [4/4] .deb paketi oluşturuluyor..."
dpkg-deb --build --root-owner-group "$STAGE_DIR" "$DIST_DIR/${PKG_NAME}.deb"
echo "==> Hazır: $DIST_DIR/${PKG_NAME}.deb"
