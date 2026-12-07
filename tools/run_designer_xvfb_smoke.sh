#!/usr/bin/env bash
# Real Avalonia/X11 app smoke checks, run serially because each diagnostic edits the document.
# This checks Linux UI integration; it is NOT Windows UIA/DPI/Narrator acceptance.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p artifacts/qa
# The .NET SDK can emit both default and RID-qualified outputs. A stale
# default-path DLL must never masquerade as validation of the newly compiled app.
app="$(find src/VisualReports.Designer.Avalonia/bin -type f \
  -path '*/Release/net10.0/VisualReports.Designer.Avalonia.dll' -printf '%T@ %p\n' \
  | sort -nr | head -1 | cut -d' ' -f2-)"
test -n "$app" && test -f "$app"
for spec in \
  'VR_DESIGNER_SMOKE_OUTPUT:designer-ui' \
  'VR_DESIGNER_TOOLBAR_RESPONSIVE_SMOKE_OUTPUT:designer-responsive-toolbar'\
  'VR_APPEARANCE_UI_SMOKE_OUTPUT:appearance-ui' \
  'VR_FIELDS_OVERFLOW_DEMO_OUTPUT:fields-overflow' \
  'VR_LARGE_DOCUMENT_SMOKE_OUTPUT:large-document' \
  'VR_OUTLINE_KEYBOARD_SMOKE_OUTPUT:outline-keyboard' \
  'VR_DELETE_SECTION_SMOKE_OUTPUT:delete-section' \
  'VR_IDE_PROPERTY_GRID_SMOKE_OUTPUT:property-grid' \
  'VR_FONT_DIALOG_SMOKE_OUTPUT:font-proof' \
  'VR_PREVIEW_LIFECYCLE_SMOKE_OUTPUT:preview-lifecycle' \
  'VR_PREVIEW_MODELESS_SMOKE_OUTPUT:preview-modeless' \
  'VR_PREVIEW_TOOLBAR_SMOKE_OUTPUT:preview-toolbar' \
  'VR_PREVIEW_KEYBOARD_SMOKE_OUTPUT:preview-keyboard' \
  'VR_PDF_BASELINE_SMOKE_OUTPUT:standard-font-baselines' \
  'VR_PDF_WIDTH_SMOKE_OUTPUT:standard-font-widths' \
  'VR_SELECTION_REDRAW_SMOKE_OUTPUT:selection-redraw' \
  'VR_FIELD_EDIT_SMOKE_OUTPUT:incremental-field-edits' \
  'VR_CHART_BASELINE_SMOKE_OUTPUT:chart-label-baselines' \
  'VR_STROKE_PROPERTIES_SMOKE_OUTPUT:line-shape-strokes'; do
  variable="${spec%%:*}"
  name="${spec#*:}"
  output="$(pwd)/artifacts/qa/${name}.txt"
  log="$(pwd)/artifacts/qa/${name}.log"
  rm -f "$output"
  status=0
  env "$variable=$output" VR_AUTO_EXIT_AFTER_SMOKE=1 \
    VR_APPEARANCE_PREFS_TEST_PATH="$(pwd)/artifacts/qa/appearance-smoke-user.json" LIBGL_ALWAYS_SOFTWARE=1 \
    xvfb-run -a -s '-screen 0 1600x1000x24' \
    timeout --signal=TERM --kill-after=3s 75s dotnet "$app" >"$log" 2>&1 || status=$?
  if [[ $status -ne 0 ]]; then
    echo "FAIL: $name native UI host exit $status"; cat "$log"; exit 1
  fi
  if ! grep -q '^PASS:' "$output" 2>/dev/null; then
    echo "FAIL: $name diagnostic did not pass"; cat "$output" "$log" 2>/dev/null || true; exit 1
  fi
  echo "PASS $name: $(head -c 250 "$output")"
done

# Verify pane preferences across two independent GUI processes, including the
# case where a very wide saved workspace is opened on a 960-pixel monitor.
prefs="$(mktemp "${TMPDIR:-/tmp}/visualreports-pane-XXXXXX")"
rm -f "$prefs"
trap 'rm -f "$prefs"' EXIT
for phase in seed reload; do
  output="$(pwd)/artifacts/qa/workspace-panes-${phase}.txt"
  log="$(pwd)/artifacts/qa/workspace-panes-${phase}.log"
  rm -f "$output"
  status=0
  env VR_WORKSPACE_PANES_PHASE="$phase" VR_WORKSPACE_PREFS_TEST_PATH="$prefs" \
    VR_WORKSPACE_PANES_SMOKE_OUTPUT="$output" VR_AUTO_EXIT_AFTER_SMOKE=1 \
    LIBGL_ALWAYS_SOFTWARE=1 \
    xvfb-run -a -s '-screen 0 1600x1000x24' \
    timeout --signal=TERM --kill-after=3s 75s dotnet "$app" >"$log" 2>&1 || status=$?
  if [[ $status -ne 0 ]] || ! grep -q '^PASS:' "$output" 2>/dev/null; then
    echo "FAIL: workspace panes $phase exit $status"; cat "$log" "$output" 2>/dev/null || true; exit 1
  fi
  echo "PASS workspace-panes-$phase: $(cat "$output")"
done
