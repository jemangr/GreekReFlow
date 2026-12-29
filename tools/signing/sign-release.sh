#!/usr/bin/env bash
# Signs a published release: sign-release.sh v1.3.4 /path/to/greekreflow-release.pem
# Needs openssl, and gh signed in to the account that publishes releases. See README.md next to this file.
set -euo pipefail
tag=${1:?the release tag, e.g. v1.3.4}
key=${2:?the private key file}
repo=${GREEKREFLOW_REPO:-Joji228/GreekReFlow}
version=${tag#v}

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
gh release download "$tag" --repo "$repo" --dir "$work" --pattern SHA256SUMS.txt --pattern "GreekReFlow-$version-*.zip"
cd "$work"

# Every zip of this version must be the one its checksum says.
for zip in GreekReFlow-"$version"-*.zip; do
  expected=$(awk -v f="$zip" '{ sub(/^\*/, "", $2); if ($2 == f) print $1 }' SHA256SUMS.txt)
  actual=$(openssl dgst -sha256 -r "$zip" | cut -d' ' -f1)
  [ -n "$expected" ] && [ "$expected" = "$actual" ] || { echo "$zip doesn't match SHA256SUMS.txt: not signed" >&2; exit 1; }
done

echo "Release $tag of $repo:"
cat SHA256SUMS.txt
read -r -p "Did you publish this release yourself, just now? Type yes to sign it: " answer
[ "$answer" = yes ] || { echo "Not signed."; exit 1; }

openssl dgst -sha256 -sign "$key" -out signature.der SHA256SUMS.txt
openssl base64 -A -in signature.der -out SHA256SUMS.txt.sig
gh release upload "$tag" SHA256SUMS.txt.sig --repo "$repo" --clobber
echo "Signed."
