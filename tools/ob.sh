#!/bin/bash
# Offline build helper for the sandbox (NuGet is blocked here). On a normal machine just use `dotnet build`.
mkdir -p /tmp/emptyfeed
exec dotnet "$1" "${@:2}" -p:RestoreSources=/tmp/emptyfeed
