# HyperCore

A job processing system: an ASP.NET Core API queues jobs, stores them in PostgreSQL, and C++
workers fetch and run them. Work in progress towards a distributed computing platform.

## Requirements (Ubuntu)

    sudo apt install -y dotnet-sdk-10.0 build-essential cmake postgresql libcurl4-openssl-dev nlohmann-json3-dev

## Setup (once)

    sudo -u postgres psql -c "CREATE ROLE hypercore LOGIN PASSWORD 'choose-a-password';"
    sudo -u postgres createdb -O hypercore hypercore

    cd src/HyperCore.Api
    dotnet user-secrets set "ConnectionStrings:Default" "Host=127.0.0.1;Database=hypercore;Username=hypercore;Password=choose-a-password"
    dotnet user-secrets set "WorkerKey" "choose-a-long-secret-of-16-or-more"
    dotnet tool install --global dotnet-ef --version "10.*"
    export PATH="$PATH:$HOME/.dotnet/tools"
    dotnet ef migrations add InitialCreate   # skip if a Migrations folder already exists

## Run

    cmake -S worker -B worker/build && cmake --build worker/build
    cd src/HyperCore.Api && dotnet run --urls http://127.0.0.1:5080

    curl -X POST http://127.0.0.1:5080/jobs -H 'Content-Type: application/json' \
         -d '{"type":"prime_count","limit":1000000}'
    curl http://127.0.0.1:5080/jobs/JOB_ID

Then start one or more workers, each in its own terminal:

    HYPERCORE_WORKER_KEY="choose-a-long-secret-of-16-or-more" ./worker/build/hypercore-worker

## Test

    dotnet test tests/HyperCore.Tests

## Not built yet

Job splitting, worker heartbeats, user authentication, rate limiting, dashboard, deployment.
