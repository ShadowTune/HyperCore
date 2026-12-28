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

Open http://127.0.0.1:5080 for the dashboard: create an account, drag in images and watch progress.
The same things can be done from the terminal:

Create an account once, then sign in to get a token (valid for 8 hours):

    curl -X POST http://127.0.0.1:5080/auth/register -H 'Content-Type: application/json' \
         -d '{"username":"yourname","password":"a-long-password"}'
    TOKEN=$(curl -s -X POST http://127.0.0.1:5080/auth/login -H 'Content-Type: application/json' \
         -d '{"username":"yourname","password":"a-long-password"}' \
         | python3 -c 'import sys,json; print(json.load(sys.stdin)["accessToken"])')

Every job and batch request needs `-H "Authorization: Bearer $TOKEN"`.

Operations: grayscale, blur, edges, thumbnail.

    curl -H "Authorization: Bearer $TOKEN" -X POST http://127.0.0.1:5080/jobs -F operation=edges -F image=@photo.jpg
    curl -H "Authorization: Bearer $TOKEN" http://127.0.0.1:5080/jobs/JOB_ID
    curl -H "Authorization: Bearer $TOKEN" -o result.png http://127.0.0.1:5080/jobs/JOB_ID/result

Batches (up to 20 images and 80 MB), shared between all running workers:

    curl -H "Authorization: Bearer $TOKEN" -X POST http://127.0.0.1:5080/batches -F operation=edges -F images=@a.jpg -F images=@b.jpg
    curl -H "Authorization: Bearer $TOKEN" http://127.0.0.1:5080/batches/BATCH_ID
    curl -H "Authorization: Bearer $TOKEN" -o results.zip http://127.0.0.1:5080/batches/BATCH_ID/download

## Scheduling

Users take turns by default, so one large batch does not block everyone else. Set `Scheduler` to
`fifo` to compare with first come, first served.

## Benchmark

With the API running and **all workers stopped**:

    HYPERCORE_WORKER_KEY="your-worker-secret" python3 tools/benchmark.py --workers 1 2 4

Each worker uses one OpenCV thread; change that with `HYPERCORE_THREADS`.

## Failure demo

Workers send heartbeats. If one dies, its job is given to another after 30 seconds (3 attempts at most).
Start a slow worker, upload an image, kill that worker with `kill -9`, then start a normal one:

    HYPERCORE_TEST_DELAY_SECONDS=60 HYPERCORE_WORKER_KEY="your-worker-secret" ./worker/build/hypercore-worker

## Cleanup

Finished jobs and their images are deleted 24 hours after upload. Change this with `RetentionHours`
(`0` keeps everything).

## Run with Docker (HTTPS)

Needs the database migrations in `src/HyperCore.Api/Migrations` (created during setup).

    sudo apt install -y docker.io docker-compose-v2
    cp .env.example .env      # then put your own secrets in .env
    sudo docker compose up --build -d

Open https://localhost. The browser warns once, because a local certificate is self-made. On a server,
set `SITE_ADDRESS` to your domain name and Caddy gets a real certificate by itself.
Only Caddy is reachable from outside; the database, API and workers stay on the private network.

    sudo docker compose logs -f api worker
    sudo docker compose down             # add -v to also delete the data

## Test

    dotnet test tests/HyperCore.Tests
    ctest --test-dir worker/build --output-on-failure

## Not built yet

Automated tests on GitHub, deployment to a public server.
