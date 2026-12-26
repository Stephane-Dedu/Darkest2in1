#!/bin/bash
# one.sh <Core|Ui> <filter>: builds that test project and runs only the tests whose name holds the filter
cd /home/user/darkest2in1; export DD3_TEST_DD1=/home/user/dd1 DD3_TEST_DD2=/home/user/dd2
dotnet build tests/DarkestDungeon3.$1.Tests -c Release -v q -p:Deploy=false -p:GameManaged=/home/user/refs/managed 2>&1 | /usr/bin/grep -E " error " | sort -u | head -8 | cut -c1-260
dotnet test tests/DarkestDungeon3.$1.Tests -c Release --no-build --nologo --filter "FullyQualifiedName~$2" 2>&1 | /usr/bin/grep -vE "^\s*$|at .*xunit|Test run for|VSTest|Starting|A total of" | cut -c1-260 | head -${3:-40}
