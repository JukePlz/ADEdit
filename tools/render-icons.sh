#!/bin/sh
# Renders every item, flag and UI icon (assets/icons/items/*.svg, assets/icons/buildings/*.svg, assets/icons/girls/*.svg, assets/icons/flags/*.svg, assets/icons/ui/*.svg, assets/icons/items/variants/*.svg) to a 64 x 64 PNG in assets/icons/png/, which both plugin builds embed
# (WinForms has no SVG renderer; GTK would need librsvg's pixbuf loader on the user's machine). The SVGs are the source:
# run this after changing one and commit both. Needs rsvg-convert (apt-get install -y librsvg2-bin).
set -e
cd "$(dirname "$0")/.."
mkdir -p assets/icons/png
for svg in assets/icons/items/*.svg assets/icons/flags/*.svg assets/icons/ui/*.svg assets/icons/items/variants/*.svg assets/icons/buildings/*.svg assets/icons/girls/*.svg; do
    name=$(basename "$svg" .svg)
    rsvg-convert -w 64 -h 64 "$svg" -o "assets/icons/png/$name.png"
done
