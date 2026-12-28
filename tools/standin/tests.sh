#!/bin/bash
# tests.sh [lines] : builds both test projects, runs them and tells what failed (with offline/runner where NuGet cannot be reached, else dotnet test)
export UseSharedCompilation=false   # no compiler stays in memory
cd /home/user/darkest2in1; export DD3_TEST_DD1=/home/user/dd1 DD3_TEST_DD2=/home/user/dd2
for p in Core Ui; do dotnet build tests/DarkestDungeon3.$p.Tests -c Release -v q -p:Deploy=false -p:GameManaged=/home/user/refs/managed 2>&1 | /usr/bin/grep -E " error " | sort -u | head -5 | cut -c1-240; done
if [ -d /home/user/nuget-feed ]; then for p in Core Ui; do dotnet tests/DarkestDungeon3.$p.Tests/bin/Release/net8.0/DarkestDungeon3.$p.Tests.dll 2>&1 | cut -c1-300 | tail -${1:-14}; done
else for p in Core Ui; do (dotnet test tests/DarkestDungeon3.$p.Tests -c Release --no-build --nologo 2>&1 | /usr/bin/grep -E "^(Passed|Failed)!|^  Failed" | cut -c1-240 | tail -${1:-14}) & done; wait; fi
