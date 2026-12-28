#include <atomic>
#include <chrono>
#include <csignal>
#include <cstdlib>
#include <iostream>
#include <thread>
#include <vector>

#include <nlohmann/json.hpp>
#include <opencv2/imgcodecs.hpp>

#include "api_client.hpp"
#include "operations.hpp"

namespace {

std::atomic<bool> stop_requested{false};
void on_signal(int) { stop_requested = true; }   // finish the current job, then exit

// Download, decode, process, encode, upload.
void run_job(ApiClient& api, const std::string& assignment) {
    std::string base;
    try {
        const auto job = nlohmann::json::parse(assignment);
        base = "/worker/jobs/" + job.at("id").get<std::string>();
        const auto operation = make_operation(job.at("operation").get<std::string>());

        const auto download = api.get(base + "/input");
        if (download.status != 200) throw std::runtime_error("could not download the image");

        const std::vector<unsigned char> bytes(download.body.begin(), download.body.end());
        const cv::Mat input = cv::imdecode(bytes, cv::IMREAD_COLOR);
        if (input.empty()) throw std::runtime_error("the file is not a readable image");

        std::vector<unsigned char> png;
        cv::imencode(".png", operation->apply(input), png);

        const auto reply = api.post(base + "/result", std::string(png.begin(), png.end()), "image/png");
        std::cout << base << " done (HTTP " << reply.status << ")" << std::endl;
    } catch (const std::exception& error) {
        std::cerr << "job failed: " << error.what() << std::endl;
        if (!base.empty()) api.post(base + "/fail");
    }
}

}  // namespace

int main() {
    const char* key = std::getenv("HYPERCORE_WORKER_KEY");
    const char* server = std::getenv("HYPERCORE_SERVER");
    if (!key) {
        std::cerr << "set HYPERCORE_WORKER_KEY\n";
        return 1;
    }
    std::signal(SIGINT, on_signal);
    std::signal(SIGTERM, on_signal);
    curl_global_init(CURL_GLOBAL_DEFAULT);
    {
        ApiClient api(server ? server : "http://127.0.0.1:5080", key);
        std::cout << "worker started" << std::endl;
        while (!stop_requested) {
            const auto response = api.post("/worker/next");
            if (response.status == 200) {
                run_job(api, response.body);
                continue;
            }
            if (response.status != 204)
                std::cerr << "server unavailable (HTTP " << response.status << "), retrying" << std::endl;
            std::this_thread::sleep_for(std::chrono::seconds(1));
        }
    }
    curl_global_cleanup();
    std::cout << "worker stopped" << std::endl;
}
