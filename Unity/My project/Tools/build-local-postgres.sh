#!/bin/bash
set -eu
project=$(cd "$(dirname "$0")/.." && pwd)
stream="$project/Assets/StreamingAssets/Market"
if [[ $(uname -sm) != "Darwin arm64" ]]; then echo "Требуется macOS arm64."; exit 1; fi
export MACOSX_DEPLOYMENT_TARGET=11.0
w=$(mktemp -d)
trap 'rm -rf "$w"' EXIT
cd "$w"
v=16.16
name=postgresql-$v.tar.bz2
url=https://ftp.postgresql.org/pub/source/v$v/$name
curl -fsSLO "$url"
printf '%s  %s\n' 9d5cd8633043b75740d5d59749c6b7365e6aeb53c47098b1a5e80bb18f87881a "$name" | shasum -a 256 -c -
tar xjf "$name"
cd postgresql-$v
./configure --prefix=/market-runtime --disable-rpath --without-icu --without-readline --without-zlib
make -j6
make install DESTDIR="$w/root"
cd "$w/root/market-runtime"
cp "$w/postgresql-$v/COPYRIGHT" .
for f in bin/*; do case "$f" in bin/postgres|bin/initdb|bin/psql|bin/pg_ctl) ;; *) rm "$f";; esac; done
rm -rf include share/doc share/man lib/pkgconfig lib/postgresql/pgxs
python3 - <<'PY'
import pathlib,os,subprocess
files=[*pathlib.Path('bin').iterdir(),*pathlib.Path('lib').rglob('*')]
for p in files:
 if not p.is_file() or p.is_symlink() or not p.read_bytes()[:4] in (bytes.fromhex('cffaedfe'),bytes.fromhex('feedfacf')):continue
 out=subprocess.check_output(['otool','-L',str(p)],text=True)
 for l in out.splitlines()[1:]:
  lib=l.strip().split(' (')[0]
  if lib.startswith('/market-runtime/'):
   dest=pathlib.Path(lib.removeprefix('/market-runtime/'))
   target='@loader_path/'+os.path.relpath(dest,p.parent)
   if dest.resolve()==p.resolve() and p.suffix=='.dylib':subprocess.run(['install_name_tool','-id',target,str(p)],check=True)
   else:subprocess.run(['install_name_tool','-change',lib,target,str(p)],check=True)
 subprocess.run(['codesign','-f','-s','-',str(p)],check=True)
PY
./bin/postgres --version && ./bin/psql --version
COPYFILE_DISABLE=1 tar -czf "$w/runtime.tar.gz" bin lib share COPYRIGHT
mkdir -p "$stream"
cp "$w/runtime.tar.gz" "$stream/postgres-macos-arm64.tar.gz"
