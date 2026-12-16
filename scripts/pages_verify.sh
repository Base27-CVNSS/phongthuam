#!/usr/bin/env bash
set -euo pipefail
base="${1%/}/"
# Wait for the canonical address, not just a cache-busting query.
for attempt in {1..35}; do
  if curl -fsSL --max-time 20 "$base" -o published.html &&
     grep -Fq "content=\"$GITHUB_SHA\"" published.html &&
     curl -fsSL --max-time 20 "${base}release.json" -o live.json &&
     cmp -s site/release.json live.json; then
    break
  fi
  echo "Awaiting $GITHUB_SHA at $base ($attempt)"
  sleep 18
done
grep -F "content=\"$GITHUB_SHA\"" published.html
cmp site/release.json live.json
grep -F 'href="./PhongThuAm-Setup-x64.exe"' published.html
if grep -Fq 'Cần đăng nhập GitHub' published.html; then exit 1; fi
for file in style.css player.js studio.ico; do
  short=$(sha256sum "site/$file" | cut -c1-16)
  slug="${file%.*}-$short.${file##*.}"
  grep -Fq "$slug" published.html
  curl -fsSL --retry 3 --retry-all-errors "${base}$slug" -o "live-$file"
  cmp "site/$file" "live-$file"
done
for attempt in {1..6}; do
  if curl -fsSL --max-time 90 "${base}PhongThuAm-Setup-x64.exe" -o PhongThuAm-Setup-x64.exe &&
     sha256sum -c site/SHA256.txt &&
     curl -fsSL "${base}SHA256.txt" | tr -d '\r' | cmp - site/SHA256.txt; then
    echo "Verified public release $GITHUB_SHA"
    exit 0
  fi
  sleep 20
done
exit 1
