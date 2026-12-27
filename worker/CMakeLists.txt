cmake_minimum_required(VERSION 3.20)
project(hypercore_worker LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
if(NOT CMAKE_BUILD_TYPE)
  set(CMAKE_BUILD_TYPE Release)   # optimised build
endif()

add_executable(prime-count main.cpp)
target_compile_options(prime-count PRIVATE -Wall -Wextra -Wpedantic)
