# Build from an extracted vanilla-host-linux-x64 bundle. Neither the game
# installation nor a save directory belongs in this build context.
ARG RUNTIME_IMAGE=mcr.microsoft.com/dotnet/runtime:8.0-noble@sha256:7f28847670838ca16b8d8e228cfacd023fe74b279927d3cd01c640ce1b453283
FROM ${RUNTIME_IMAGE}
ARG INSTALL_SYSTEM_LIBS=true
RUN if [ "$INSTALL_SYSTEM_LIBS" = true ]; then \
      apt-get update && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
        bash coreutils libsdl2-2.0-0 libgl1 libgl1-mesa-dri libegl1 libegl-mesa0 libopenal1 liblz4-1 \
        && rm -rf /var/lib/apt/lists/*; \
    else test "$INSTALL_SYSTEM_LIBS" = false; fi
WORKDIR /opt/vanilla
COPY start.sh vanilla-edge LICENSE.Go.txt ./
COPY host/0Harmony.dll host/LICENSE.Harmony.txt host/Unified.VanillaHost.deps.json \
     host/Unified.VanillaHost.dll host/Unified.VanillaHost.runtimeconfig.json host/liblwjgl_lz4.so ./host/
RUN chmod 755 ./start.sh ./vanilla-edge && dotnet --list-runtimes
ENV GAME_DIR=/game STATE_DIR=/state HOME=/tmp/vanilla
USER 1000:1000
STOPSIGNAL SIGTERM
ENTRYPOINT ["/opt/vanilla/start.sh"]
