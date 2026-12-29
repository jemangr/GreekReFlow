# Signed updates

The app checks an update's files against `SHA256SUMS.txt`. That finds damaged downloads, but not a fake release: whoever
can publish on GitHub can also publish matching checksums. With a signature, the app only installs releases signed with
a key that is not on GitHub.

Signing is off until a public key is in `src/GreekFlow.Core/Updates/ReleaseSignature.cs`.

## Once: make the key

On your own computer, outside the repository:

```
openssl ecparam -name prime256v1 -genkey -noout | openssl pkcs8 -topk8 -v2 aes-256-cbc -out greekreflow-release.pem
openssl ec -in greekreflow-release.pem -pubout -outform DER | openssl base64 -A
```

The first command asks for a password for the key. The second prints the public key: put it in `PublicKeys`.

- Never put `greekreflow-release.pem` in the repository, in a GitHub secret or in a chat.
- Keep a second copy somewhere else (a USB stick), and its password apart from it. If the key is lost, the installed
  versions accept no more updates, and people have to download the new one by hand.

## Every release after that

1. Publish the release as usual and wait for its files.
2. `tools/signing/sign-release.sh v1.3.4 /path/to/greekreflow-release.pem`

Until step 2 is done, versions that have the key don't offer the release at all. Versions from before the key check only
the checksums, as they always did.

## Changing the key

Add the new public key next to the old one, publish that version signed with the old key, and use the new key from the
next release on. Remove the old key once hardly anyone is on a version that has only that.
