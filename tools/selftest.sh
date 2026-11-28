#!/bin/bash
# Usage: tools/selftest.sh ; the bot plays all 24 stages in the last test build and photographs every screen, without sound.
cd "$(dirname "$0")/.."; V=$PWD/verification/shots; rm -rf $V; mkdir -p $V
export DISPLAY=${DISPLAY:-:0}
PULSE_SERVER=/nonexistent timeout -s KILL ${1:-1500} ~/work/_tools/heavy.sh Builds/test-linux/Alufei.x86_64 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -selftest ${QUICK:+-quick} ${STAGES:+-stages $STAGES} -shots $V -logFile $V/selftest.log
r=$?; echo "selftest exit=$r"
grep -E "CHECK|Exception|NullReference|Missing" $V/selftest.log | sort | uniq -c | sort -rn | head -50
exit $r
