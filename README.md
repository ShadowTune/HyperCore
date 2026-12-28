# HyperCore

A distributed image processing platform. An ASP.NET Core API accepts images, stores job
information in PostgreSQL, and C++/OpenCV workers fetch and process them. Work in progress.

## Requirements (Ubuntu)

    sudo apt install -y dotnet-sdk-10.0 build-essential cmake postgresql \
        libcurl4-openssl-dev nlohmann-json3-dev libopencv-dev libgtest-dev

## Setup (once)

    sudo -u postgres psql -c "CREATE ROLE hypercore LOGIN PASSWORD 'choose-a-password';"
    sudo -u postgres createdb -O hypercore hypercore

    cd src/HyperCore.Api
    dotnet user-secrets set "ConnectionStrings:Default" "Host=127.0.0.1;Database=hypercore;Username=hypercore;Password=choose-a-password"
    dotnet user-secrets set "WorkerKey" "choose-a-long-secret-of-16-or-more"
    dotnet tool install --global dotnet-ef --version "10.*"
    export PATH="$PATH:$HOME/.dotnet/tools"
    dotnet ef migrations add InitialCreate   # use another name if migrations already exist

## Run

    cmake -S worker -B worker/build && cmake --build worker/build
    cd src/HyperCore.Api && dotnet run --urls http://127.0.0.1:5080

In other terminals, one per worker:

    OPENCV_IO_MAX_IMAGE_PIXELS=16000000 HYPERCORE_WORKER_KEY="your-worker-secret" ./worker/build/hypercore-worker

## Use

Operations: grayscale, blur, edges, thumbnail.

    curl -X POST http://127.0.0.1:5080/jobs -F operation=edges -F image=@photo.jpg
    curl http://127.0.0.1:5080/jobs/JOB_ID
    curl -o result.png http://127.0.0.1:5080/jobs/JOB_ID/result

Batches (up to 20 images), shared between all running workers:

    curl -X POST http://127.0.0.1:5080/batches -F operation=edges -F images=@a.jpg -F images=@b.jpg
    curl http://127.0.0.1:5080/batches/BATCH_ID
    curl -o results.zip http://127.0.0.1:5080/batches/BATCH_ID/download

## Failure demo

Workers send heartbeats. If one dies, its job is given to another after 30 seconds (3 attempts at most).
Start a slow worker, upload an image, kill that worker with `kill -9`, then start a normal one:

    HYPERCORE_TEST_DELAY_SECONDS=60 HYPERCORE_WORKER_KEY="your-worker-secret" ./worker/build/hypercore-worker

## Test

    dotnet test tests/HyperCore.Tests
    ctest --test-dir worker/build --output-on-failure

## Not built yet

User accounts, rate limits,
dashboard, HTTPS, cleanup of old images, deployment.
