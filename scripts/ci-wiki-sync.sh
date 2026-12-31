#!/usr/bin/env bash
# Publishes the generated pages to the wiki, which is a git repository of its own (E36, ADR 0036).
# Usage: ci-wiki-sync.sh PAGES_FOLDER WIKI_REMOTE
# The wiki ends up with exactly the pages of the folder, in a normal commit: its history is never rewritten.
set -euo pipefail

pages=$1
remote=$2
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

# GitHub only creates the wiki's repository when its first page is saved by hand, on the site.
if ! git ls-remote --exit-code "$remote" HEAD > /dev/null 2> "$work/error"; then
  if [ -s "$work/error" ] && ! grep -qiE "not found|does not exist|does not appear to be a git repository" "$work/error"; then
    cat "$work/error" >&2
    exit 1
  fi
  echo "::warning::A wiki ainda não existe: na aba Wiki do GitHub, clique em 'Create the first page' e salve. Depois rode este fluxo de novo."
  exit 0
fi

git clone -q --depth 1 "$remote" "$work/wiki"
find "$work/wiki" -mindepth 1 -maxdepth 1 ! -name .git -exec rm -rf {} +
cp "$pages"/* "$work/wiki/"
cd "$work/wiki"
git add -A
if git diff --cached --quiet; then
  echo "A wiki já estava igual."
  exit 0
fi
git -c user.name="github-actions[bot]" -c user.email="41898282+github-actions[bot]@users.noreply.github.com" \
  commit -q -m "Sync from docs/wiki${GITHUB_SHA:+ ($GITHUB_SHA)}"
git push -q origin HEAD
echo "Wiki atualizada: $(git diff-tree --no-commit-id --name-only -r HEAD 2> /dev/null | wc -l) arquivo(s)."
