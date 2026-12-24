#!/usr/bin/env bash
set -e
echo "Building YesMusic core..."
cmake -S core -B build/host
cmake --build build/host -j
echo "Building YesMusic .NET app..."
dotnet build app/YesMusic/YesMusic.csproj -c Release
echo "Build complete."
