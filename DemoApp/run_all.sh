#!/bin/bash

# Script to build or run all Interactions demos under DemoApp/Interactions/.
# Usage:
#   ./run_all.sh              # Run all Interactions demos (Gemini Developer API)
#   ./run_all.sh --vertex     # Run all Interactions demos (Vertex AI)
#   ./run_all.sh build        # Build all Interactions demos without running

MODE="run"
RUN_ARGS=()
for arg in "$@"; do
  if [ "$arg" = "build" ]; then
    MODE="build"
  else
    RUN_ARGS+=("$arg")
  fi
done

echo "Mode: $MODE"

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" &> /dev/null && pwd )"
cd "$SCRIPT_DIR"

NAMES=()
STATUSES=()
EXIT_CODE=0

while read -r csproj; do
  if [[ "$csproj" == *"/obj/"* ]] || [[ "$csproj" == *"/bin/"* ]]; then
    continue
  fi

  dir=$(dirname "$csproj")
  dir_name="${dir#./}"

  echo "----------------------------------------"
  echo "Processing $dir_name ..."

  if [ "$MODE" = "build" ]; then
    dotnet build "$csproj" < /dev/null
    res=$?
  else
    (cd "$dir" && dotnet run -- "${RUN_ARGS[@]}" < /dev/null)
    res=$?
  fi

  NAMES+=("$dir_name")
  if [ $res -eq 0 ]; then
    STATUSES+=("PASS")
  else
    STATUSES+=("FAIL")
    EXIT_CODE=1
  fi
done < <(find ./Interactions -name "*.csproj" | sort)

echo "========================================"
echo "Summary Report Card:"
echo "========================================"

for i in "${!NAMES[@]}"; do
  if [ "${STATUSES[$i]}" = "PASS" ]; then
    echo "✅ ${NAMES[$i]}"
  else
    echo "❌ ${NAMES[$i]}"
  fi
done

exit "$EXIT_CODE"
