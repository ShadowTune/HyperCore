#include <atomic>
#include <chrono>
#include <csignal>
#include <cstdlib>
#include <iostream>
#include <memory>
#include <string>
#include <thread>

#include <curl/curl.h>
#include <nlohmann/json.hpp>

#include "primes.hpp"

namespace {

using json = nlohmann::json;

std::atomic<bool> stop_requested{false};
void on_signal(int) { stop_requested = true; }   // finish the current job, then exit

struct Response {
    long status = 0;   // 0 = the server could not be reached
    std::string body;
};

// RAII: the curl handle is freed automatically when the client goes out of scope.
class ApiClient {
public:
    ApiClient(std::string server, const std::string& key)
        : server_(std::move(server)), curl_(curl_easy_init(), curl_easy_cleanup),
          headers_(nullptr, curl_slist_free_all) {
        auto* list = curl_slist_append(nullptr, "Content-Type: application/json");
        headers_.reset(curl_slist_append(list, ("X-Worker-Key: " + key).c_str()));
    }

    Response post(const std::string& path, const std::string& body = "") {
        Response response;
        const auto url = server_ + path;
        curl_easy_setopt(curl_.get(), CURLOPT_URL, url.c_str());
        curl_easy_setopt(curl_.get(), CURLOPT_HTTPHEADER, headers_.get());
        curl_easy_setopt(curl_.get(), CURLOPT_COPYPOSTFIELDS, body.c_str());
        curl_easy_setopt(curl_.get(), CURLOPT_TIMEOUT, 10L);
        curl_easy_setopt(curl_.get(), CURLOPT_WRITEFUNCTION, collect);
        curl_easy_setopt(curl_.get(), CURLOPT_WRITEDATA, &response.body);
        if (curl_easy_perform(curl_.get()) == CURLE_OK)
            curl_easy_getinfo(curl_.get(), CURLINFO_RESPONSE_CODE, &response.status);
        return response;
    }

private:
    static std::size_t collect(char* data, std::size_t size, std::size_t count, void* out) {
        static_cast<std::string*>(out)->append(data, size * count);
        return size * count;
    }

    std::string server_;
    std::unique_ptr<CURL, decltype(&curl_easy_cleanup)> curl_;   // one handle reuses the connection
    std::unique_ptr<curl_slist, decltype(&curl_slist_free_all)> headers_;
};

void run_job(ApiClient& api, const std::string& assignment) {
    std::string id;
    try {
        const auto job = json::parse(assignment);
        id = job.at("id").get<std::string>();
        const auto limit = job.at("limit").get<std::uint64_t>();
        if (limit < 2 || limit > 100'000'000) throw std::out_of_range("limit");

        const auto count = count_primes_below(limit);
        const auto reply = api.post("/worker/jobs/" + id + "/result", json{{"count", count}}.dump());
        std::cout << "job " << id << ": " << count << " (HTTP " << reply.status << ")" << std::endl;
    } catch (const std::exception& error) {
        std::cerr << "job failed: " << error.what() << std::endl;
        if (!id.empty()) api.post("/worker/jobs/" + id + "/fail");
    }
}

}  // namespace

int main() {
    const char* key = std::getenv("HYPERCORE_WORKER_KEY");   // not an argument: `ps` would show it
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
                continue;   // there may be more work waiting
            }
            if (response.status != 204)
                std::cerr << "server unavailable (HTTP " << response.status << "), retrying" << std::endl;
            std::this_thread::sleep_for(std::chrono::seconds(1));
        }
    }
    curl_global_cleanup();
    std::cout << "worker stopped" << std::endl;
}
