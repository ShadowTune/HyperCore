#include "heartbeat.hpp"

#include <condition_variable>
#include <mutex>

#include "api_client.hpp"

Heartbeat::Heartbeat(std::string server, std::string key, std::string path, std::chrono::seconds interval)
    : thread_([=](std::stop_token stop) {
          ApiClient api(server, key);   // its own client: a curl handle must not be shared by threads
          std::mutex mutex;
          std::condition_variable_any wake;
          std::unique_lock lock(mutex);
          // Sleeps for the interval, but wakes immediately when asked to stop.
          while (!wake.wait_for(lock, stop, interval, [] { return false; }) && !stop.stop_requested())
              if (api.post(path).status == 409) return;   // the job was given to someone else
      }) {}
