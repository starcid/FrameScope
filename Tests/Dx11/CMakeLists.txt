cmake_minimum_required(VERSION 3.20)
project(FrameScopeNative LANGUAGES CXX)

add_executable(Dx11 WIN32 main.cpp)
target_compile_features(Dx11 PRIVATE cxx_std_20)
target_compile_definitions(Dx11 PRIVATE UNICODE _UNICODE)
target_compile_options(Dx11 PRIVATE /W4 /EHsc)
target_link_libraries(Dx11 PRIVATE d3d11 user32)