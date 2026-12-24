cmake_minimum_required(VERSION 3.16)
project(yescore CXX C)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_POSITION_INDEPENDENT_CODE ON)

include_directories(include)

add_library(yescore SHARED
    src/core.cpp
)

set_target_properties(yescore PROPERTIES
    OUTPUT_NAME "yescore"
)
