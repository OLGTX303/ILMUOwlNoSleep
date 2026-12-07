# Unity twin players on the server: one Linux player per scenario, rendering off screen (Xvfb + Mesa, the host's
# Intel GPU through /dev/dri when it works, software GL when not). The player itself is not in git: build it from the
# editor (Linux, all four scenes, see Assets/Twin/Editor/StripLocalModels.cs) and copy it to deploy/unity-build/.
FROM ubuntu:24.04
RUN apt-get update && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
      xvfb libgl1 libglu1-mesa libegl1 libgl1-mesa-dri mesa-vulkan-drivers libvulkan1 \
      libxcursor1 libxrandr2 libxi6 libxinerama1 libgtk-3-0 ca-certificates \
    && rm -rf /var/lib/apt/lists/*
COPY unity-start.sh /usr/local/bin/unity-start
RUN chmod +x /usr/local/bin/unity-start
CMD ["unity-start"]
