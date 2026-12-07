#!/bin/bash
WT='C:\Users\zyn_z\workspace\historically-accurate-combat-simulator\.claude\worktrees'
robocopy "$WT\agent-a1bd703239a247bd1\unity\Library" "$WT\agent-a6371ea9a25c37c1a\unity\Library" //MIR //MT:8 //NFL //NDL //NP //R:1 //W:1 > "$(dirname "$0")/robocopy.log" 2>&1
echo "rc=$?" >> "$(dirname "$0")/robocopy.log"
