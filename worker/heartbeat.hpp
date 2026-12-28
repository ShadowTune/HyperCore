#pragma once
#include <chrono>
#include <string>
#include <thread>

// Tells the server "still working" from a background thread for as long as this object lives.
// RAII: the thread starts in the constructor and is stopped and joined in the destructor,
// even if processing throws.
class Heartbeat {
public:
    Heartbeat(std::string server, std::string key, std::string path, std::chrono::seconds interval);

private:
    std::jthread thread_;
};
