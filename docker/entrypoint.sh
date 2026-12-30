#!/bin/sh
set -eu

if [ "$#" -eq 0 ]; then
	set -- api
fi

case "$1" in
	api)
		shift
		exec /app/api/Api "$@"
		;;
	*)
		echo "Unsupported command: $1" >&2
		exit 2
		;;
esac
