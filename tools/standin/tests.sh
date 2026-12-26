#!/bin/bash
# builds both test projects, runs them side by side and groups what failed
cd /home/user/darkest2in1; export DD3_TEST_DD1=/home/user/dd1 DD3_TEST_DD2=/home/user/dd2
for p in Core Ui; do dotnet build tests/DarkestDungeon3.$p.Tests -c Release -v q -p:Deploy=false -p:GameManaged=/home/user/refs/managed 2>&1 | /usr/bin/grep -E " error " | sort -u | head -5 | cut -c1-240; done
for p in Core Ui; do (dotnet test tests/DarkestDungeon3.$p.Tests -c Release --no-build --nologo --logger "trx;LogFileName=/tmp/$p.trx" 2>&1 | /usr/bin/grep -E "^(Passed|Failed)!" | cut -c1-140) & done; wait
for p in Core Ui; do python3 /tmp/trx.py /tmp/$p.trx | cut -c1-300 | head -${1:-14}; done
