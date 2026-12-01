#!/bin/sh
set -e

if [ $# -lt 1 ]; then
    echo "Usage: $0 <fuge filename>" >&2
    exit 1
fi

input="$1"
basename="${input##*/}"

dotnet build --no-restore --verbosity quiet

output="out/${basename%.*}.c"
dotnet run --no-restore --no-build --project src/fuge -- emit "$input" "$output"

output="out/${basename%.*}.o"
dotnet run --no-restore --no-build --project src/fuge -- compile "$input" "$output"

asm_output="out/${basename%.*}.asm"
otool -tvV -arch arm64 "$asm_output" > "$asm_output"
echo "otool wrote $asm_output"
