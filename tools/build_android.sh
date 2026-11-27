#!/bin/bash
# Usage: tools/build_android.sh ; builds the signed release APK. The password is read from outside the repository,
# the keystore lives in ~/.android/alufei-hashelet.keystore (never committed). Same key for every release.
cd "$(dirname "$0")/.."
set -a; . ~/work/_secrets/alufei-hashelet-android.env; set +a
tools/run.sh Android BuildAndroid -buildTarget Android; r=$?
unset ALUFEI_KEYSTORE_PASS
[ $r -eq 0 ] && ls -la Builds/android/alufei-hashelet.apk
exit $r
