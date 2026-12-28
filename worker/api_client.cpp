#include "api_client.hpp"

namespace {
std::size_t collect(char* data, std::size_t size, std::size_t count, void* out) {
    static_cast<std::string*>(out)->append(data, size * count);
    return size * count;
}
}  // namespace

ApiClient::ApiClient(std::string server, const std::string& key)
    : server_(std::move(server)), key_header_("X-Worker-Key: " + key), curl_(curl_easy_init(), curl_easy_cleanup) {}

Response ApiClient::get(const std::string& path) { return send(path, nullptr, ""); }

Response ApiClient::post(const std::string& path, const std::string& body, const std::string& content_type) {
    return send(path, &body, content_type);
}

Response ApiClient::send(const std::string& path, const std::string* body, const std::string& content_type) {
    Response response;
    const auto url = server_ + path;
    std::unique_ptr<curl_slist, decltype(&curl_slist_free_all)> headers(
        curl_slist_append(nullptr, key_header_.c_str()), curl_slist_free_all);
    if (body) curl_slist_append(headers.get(), ("Content-Type: " + content_type).c_str());

    curl_easy_reset(curl_.get());   // clears options but keeps the connection open
    curl_easy_setopt(curl_.get(), CURLOPT_URL, url.c_str());
    curl_easy_setopt(curl_.get(), CURLOPT_HTTPHEADER, headers.get());
    curl_easy_setopt(curl_.get(), CURLOPT_TIMEOUT, 60L);
    curl_easy_setopt(curl_.get(), CURLOPT_WRITEFUNCTION, collect);
    curl_easy_setopt(curl_.get(), CURLOPT_WRITEDATA, &response.body);
    if (body) {
        curl_easy_setopt(curl_.get(), CURLOPT_POSTFIELDSIZE, static_cast<long>(body->size()));
        curl_easy_setopt(curl_.get(), CURLOPT_POSTFIELDS, body->data());   // no copy of the image
    }
    if (curl_easy_perform(curl_.get()) == CURLE_OK)
        curl_easy_getinfo(curl_.get(), CURLINFO_RESPONSE_CODE, &response.status);
    return response;
}
