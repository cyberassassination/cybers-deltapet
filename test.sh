#!/bin/zsh
set -euo pipefail
cd "${0:A:h}"
mkdir -p build
swiftc -g -D QA Sources/*.swift qa/Tests.swift -o build/PartyTests
./build/PartyTests
