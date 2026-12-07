#!/bin/bash
# One player per scene in $TWIN_SCENES on a shared virtual display; if any player exits, the container restarts.
rm -f /tmp/.X99-lock   # left behind when the container restarts
Xvfb :99 -screen 0 320x180x24 -nolisten tcp &
export DISPLAY=:99
sleep 1
for s in $TWIN_SCENES; do
  /opt/twin/ilmu-twin.x86_64 -twinScene "$s" -screen-fullscreen 0 -screen-width 320 -screen-height 180 \
    -twinFps "${TWIN_FPS:-10}" -logFile - $UNITY_ARGS 2>&1 | sed "s/^/[$s] /" &
done
wait -n
exit 1
