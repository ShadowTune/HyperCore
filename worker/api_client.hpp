#pragma once
#include <memory>
#include <string>
#include <curl/curl.h>

struct Response {
    long status = 0;   // 0 = the server could not be reached
    std::string body;  // may hold binary data such as an image
};

// Knows HTTP and nothing about images. RAII frees the curl resources automatically.
class ApiClient {
public:
    ApiClient(std::string server, const std::string& key);
    Response get(const std::string& path);
    Response post(const std::string& path, const std::string& body = "",
                  const std::string& content_type = "application/json");

private:
    Response send(const std::string& path, const std::string* body, const std::string& content_type);

    std::string server_;
    std::string key_header_;
    std::unique_ptr<CURL, decltype(&curl_easy_cleanup)> curl_;
};
