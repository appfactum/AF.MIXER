#!/bin/sh
# Baut die MP3-Bibliothek LAME (LGPL) für Apple-Chips und Intel: build-lame.sh <Zieldatei libmp3lame.dylib>
# macOS liest MP3, schreibt es aber nicht. Quelle: LAME 3.100, Prüfsumme wie bei Homebrew und Debian.
set -e
target=$1
[ -f "$target" ] && exit 0
version=3.100
checksum=ddfe36cab873794038ae2c1210557ad34857a4b6bdc515785d1da9e175b1da1e
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
curl -fsSL -o "$work/lame.tar.gz" "https://downloads.sourceforge.net/project/lame/lame/$version/lame-$version.tar.gz"
echo "$checksum  $work/lame.tar.gz" | shasum -a 256 -c - >/dev/null
for architecture in arm64 x86_64; do
  mkdir -p "$work/$architecture"
  tar -xzf "$work/lame.tar.gz" -C "$work/$architecture" --strip-components 1
  (
    cd "$work/$architecture"
    # Die Liste öffentlicher Funktionen nennt auch eine veraltete und die des weggelassenen Decoders.
    sed -i '' -e '/lame_init_old/d' -e '/decode/d' -e '/^hip_/d' include/libmp3lame.sym
    host=$([ "$architecture" = arm64 ] && echo aarch64-apple-darwin || echo x86_64-apple-darwin)
    CC="clang -arch $architecture" CFLAGS="-O3 -mmacosx-version-min=12.0 -Wno-everything" LDFLAGS="-mmacosx-version-min=12.0" \
      ./configure --host="$host" --enable-shared --disable-static --disable-frontend --disable-decoder --disable-nasm >/dev/null
    make -j4 >/dev/null
  )
done
mkdir -p "$(dirname "$target")"
lipo -create "$work"/arm64/libmp3lame/.libs/libmp3lame.0.dylib "$work"/x86_64/libmp3lame/.libs/libmp3lame.0.dylib -output "$target"
install_name_tool -id @rpath/libmp3lame.dylib "$target"
