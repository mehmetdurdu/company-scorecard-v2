#!/bin/sh
# tools/test-min.sh <minimum> <command...> — runs a dotnet test command and fails when it ran fewer
# tests than <minimum> (review 0001, L-2). `--ignore-exit-code 8` lets a module with no selected test
# pass; without a floor, a broken selector or a lost Category trait would run zero tests and be green.
# Raise the floor when tests are added; lowering it is a reviewed change, like weakening a test.
min=$1; shift
case "$min" in ''|*[!0-9]*) echo "usage: tools/test-min.sh <minimum> <command...>" >&2; exit 2 ;; esac
out=$(mktemp) || exit 2
trap 'rm -f "$out"' EXIT
"$@" >"$out" 2>&1; rc=$?
cat "$out"
[ "$rc" -eq 0 ] || exit "$rc"
# CI output carries ANSI colour codes even when piped (e.g. ESC[m before "total:"): strip them first.
esc=$(printf '\033')
total=$(sed "s/${esc}\[[0-9;]*[A-Za-z]//g" "$out" | grep -E '^[[:space:]]*total:[[:space:]]*[0-9]+' | awk '{ s += $2 } END { print s + 0 }')
if [ "$total" -lt "$min" ]; then
  echo "test-min: ran $total test(s), expected at least $min" >&2
  exit 1
fi
echo "test-min: ran $total test(s) (floor $min)"
