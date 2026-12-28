FROM ubuntu:24.04 AS build
RUN apt-get update && apt-get install -y --no-install-recommends \
    g++ cmake make libcurl4-openssl-dev nlohmann-json3-dev libopencv-dev
COPY . /src
RUN cmake -S /src -B /build && cmake --build /build --target hypercore-worker -j"$(nproc)"

# Only the libraries needed to run, not the compiler.
FROM ubuntu:24.04
RUN apt-get update && apt-get install -y --no-install-recommends \
    libcurl4t64 libopencv-core406t64 libopencv-imgproc406t64 libopencv-imgcodecs406t64 \
    && rm -rf /var/lib/apt/lists/*
COPY --from=build /build/hypercore-worker /usr/local/bin/
USER nobody
CMD ["hypercore-worker"]
