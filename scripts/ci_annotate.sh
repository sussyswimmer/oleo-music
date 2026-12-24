#!/usr/bin/env bash
# Turns compiler errors and warnings in an xcodebuild log into GitHub annotations, so
# they show on the commit and in the checks API without opening the full log.
#
#     scripts/ci_annotate.sh build.log
set -euo pipefail
# (grep finding nothing is fine: each one is wrapped in "|| true".)

log=${1:?usage: ci_annotate.sh LOG}
[ -f "$log" ] || exit 0
root=${GITHUB_WORKSPACE:-$PWD}

# "/path/File.swift:12:5: error: message" (column optional), de-duplicated: xcodebuild
# repeats a diagnostic once per architecture.
{ grep -E '^/[^:]+:[0-9]+(:[0-9]+)?: (error|warning): ' "$log" || true; } | sort -u | while IFS= read -r line; do
    file=${line%%:*}
    rest=${line#*:}
    number=${rest%%:*}
    rest=${rest#*:}
    if [[ $rest =~ ^[0-9]+: ]]; then
        column=${rest%%:*}
        rest=${rest#*: }
    else
        column=1
        rest=${rest# }
    fi
    kind=${rest%%:*}
    message=${rest#*: }
    echo "::$kind file=${file#"$root"/},line=$number,col=$column::$message"
done

# Errors with no file, such as signing or linker failures.
{ grep -E '^(xcodebuild: )?error: ' "$log" || true; } | sort -u | while IFS= read -r line; do
    echo "::error::${line#*error: }"
done

# Swift Testing's closing line, e.g. "Test run with 21 tests in 2 suites passed after 0.1 seconds."
{ grep -E 'Test run with [0-9]+ tests?' "$log" || true; } | tail -1 | while IFS= read -r line; do
    echo "::notice::Test run${line#*Test run}"
done
