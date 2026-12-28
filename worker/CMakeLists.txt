cmake_minimum_required(VERSION 3.20)
project(hypercore_worker LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
if(NOT CMAKE_BUILD_TYPE)
  set(CMAKE_BUILD_TYPE Release)
endif()

find_package(CURL REQUIRED)
find_package(nlohmann_json 3 REQUIRED)

add_executable(hypercore-worker main.cpp primes.cpp)
target_compile_options(hypercore-worker PRIVATE -Wall -Wextra -Wpedantic)
target_link_libraries(hypercore-worker PRIVATE CURL::libcurl nlohmann_json::nlohmann_json)
