cmake_minimum_required(VERSION 3.20)
project(hypercore_worker LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
if(NOT CMAKE_BUILD_TYPE)
  set(CMAKE_BUILD_TYPE Release)
endif()
add_compile_options(-Wall -Wextra)

find_package(CURL REQUIRED)
find_package(Threads REQUIRED)
find_package(nlohmann_json 3 REQUIRED)
find_package(OpenCV REQUIRED COMPONENTS core imgproc imgcodecs)

add_library(operations STATIC operations.cpp)
target_include_directories(operations PUBLIC ${CMAKE_CURRENT_SOURCE_DIR} ${OpenCV_INCLUDE_DIRS})
target_link_libraries(operations PUBLIC ${OpenCV_LIBS})

add_executable(hypercore-worker main.cpp api_client.cpp heartbeat.cpp)
target_link_libraries(hypercore-worker PRIVATE operations CURL::libcurl Threads::Threads nlohmann_json::nlohmann_json)

find_package(GTest)
if(GTest_FOUND)
  enable_testing()
  add_executable(worker-tests tests/operations_test.cpp)
  target_link_libraries(worker-tests PRIVATE operations GTest::gtest_main)
  add_test(NAME operations COMMAND worker-tests)
endif()
