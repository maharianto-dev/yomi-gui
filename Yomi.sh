#!/bin/sh
# Starts the published Yomi build in its terminal launcher. Double-click it, or run it from a terminal.

here=$(dirname "$(readlink -f "$0")")
app="$here/publish/linux-x64/YomiGui"

if [ ! -x "$app" ]; then
    printf 'Yomi has not been published yet. Run this in %s:\n\n' "$here"
    printf '  dotnet publish src/YomiGui -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o publish/linux-x64\n\n'
    printf 'Press Enter to close.'
    read -r _
    exit 1
fi

exec "$app" "$@"
