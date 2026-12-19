#!/bin/sh
# Managed by sharedkernel-repo baseline (sha256 7857eed05c089fe3aac9fe1bcc6390f9d51681b23dc724528d36826fc641efde); change the baseline configuration instead of editing this file.
set -eu

usage() {
    printf '%s\n' \
        'Usage: bootstrap-dotnet.sh [--install] [--global-json PATH] [--install-dir PATH] [--help]' \
        '' \
        'Checks for the exact .NET SDK that global.json pins. Without --install nothing is downloaded.' \
        '  --install           download, verify and install the missing SDK side by side' \
        '  --global-json PATH  read the pinned version from PATH instead of the repository global.json' \
        '  --install-dir PATH  merge the SDK into the dotnet root PATH without replacing existing files;' \
        '                      by default the SDK is installed under bin/sharedkernel-dotnet/<version>/<rid>' \
        '  --help              print this text'
}

fail() {
    printf 'bootstrap-dotnet: %s\n' "$1" >&2
    exit 1
}

check_installed() {
    available=$("$1" --list-sdks) || available=
    match=$(printf '%s\n' "${available}" | awk -v expected="${sdk}" '$1 == expected { print "yes"; exit }')
    installed=false
    [ "${match}" != yes ] || installed=true
}

download() {
    remote=${1#https://}
    remote=${remote%%/*}
    curl --disable --fail --silent --show-error --proto '=https' --connect-timeout 15 \
        --max-time "$3" --max-filesize "$4" --output "$2" -- "$1" ||
        fail "failed to download $1 (host ${remote}); the SDK bootstrap needs outbound HTTPS to builds.dotnet.microsoft.com"
}

install=false
global_json=
install_dir=
while [ "$#" -gt 0 ]; do
    case "$1" in
        --install) install=true ;;
        --global-json)
            [ "$#" -ge 2 ] && [ -n "$2" ] || fail '--global-json requires a path'
            global_json=$2
            shift
            ;;
        --install-dir)
            [ "$#" -ge 2 ] && [ -n "$2" ] || fail '--install-dir requires a path'
            install_dir=$2
            shift
            ;;
        --help | -h)
            usage
            exit 0
            ;;
        *)
            usage >&2
            option=$(printf '%s' "$1" | tr -d '[:cntrl:]')
            fail "unknown option: ${option}"
            ;;
    esac
    shift
done

root=$(CDPATH='' cd -- "$(dirname -- "$0")/.." && pwd -P) || fail 'could not find the repository root'
[ -n "${global_json}" ] || global_json=${root}/global.json
[ -f "${global_json}" ] || fail "global.json not found: ${global_json}"
command -v jq >/dev/null 2>&1 || fail 'jq is required to read global.json'
sdk=$(jq -er '.sdk.version | strings | select(test("\\A[0-9]{1,2}\\.[0-9]{1,3}\\.[0-9]{1,4}(-[0-9A-Za-z]+(\\.[0-9A-Za-z]+)*)?\\z"))' "${global_json}") ||
    fail "${global_json} must specify an exact SDK version"
installed=false
if command -v dotnet >/dev/null 2>&1; then
    check_installed dotnet
fi
if [ "${installed}" = true ]; then
    printf 'SDK %s is already installed.\n' "${sdk}"
    exit 0
fi
if [ -n "${install_dir}" ] && [ -f "${install_dir}/sdk/${sdk}/dotnet.dll" ]; then
    printf 'SDK %s is already installed in %s.\n' "${sdk}" "${install_dir}"
    exit 0
fi

host_os=$(uname -s)
host_arch=$(uname -m)
host=dotnet
extension=tar.gz
case "${host_os}" in
    Linux)
        os=linux
        libc=$(ldd --version 2>&1 || :)
        case "${libc}" in
            *musl*) os=linux-musl ;;
            *) ;;
        esac
        ;;
    Darwin) os=osx ;;
    MINGW* | MSYS* | CYGWIN*)
        os=win
        host=dotnet.exe
        extension=zip
        ;;
    *) fail 'unsupported .NET SDK bootstrap operating system' ;;
esac
case "${host_arch}" in
    x86_64 | amd64) architecture=x64 ;;
    i?86) architecture=x86 ;;
    aarch64 | arm64 | ARM64) architecture=arm64 ;;
    armv7* | armv8l) architecture=arm ;;
    *) fail 'unsupported .NET SDK bootstrap architecture' ;;
esac

rid=${os}-${architecture}
parent=${root}/bin/sharedkernel-dotnet/${sdk}
target=${parent}/${rid}
if [ -z "${install_dir}" ] && [ -x "${target}/${host}" ]; then
    check_installed "${target}/${host}"
fi
if [ "${installed}" = true ]; then
    printf 'SDK %s is already installed at %s.\n' "${sdk}" "${target}"
    exit 0
fi
if [ "${install}" != true ]; then
    printf 'bootstrap-dotnet: SDK %s is required by %s but is not installed.\n' "${sdk}" "${global_json}" >&2
    fail "To install it side by side without removing other SDKs, run again with --install."
fi

lock=
scratch=
cleanup() {
    [ -z "${scratch}" ] || rm -rf -- "${scratch}"
    [ -z "${lock}" ] || rmdir -- "${lock}"
}
trap cleanup EXIT
trap 'exit 1' HUP INT TERM
if [ -n "${install_dir}" ]; then
    mkdir -p -- "${install_dir}"
    scratch=$(mktemp -d "${TMPDIR:-/tmp}/bootstrap-dotnet.XXXXXXXX") || fail 'could not stage the SDK download'
else
    mkdir -p -- "${parent}"
    mkdir -- "${target}.lock" || fail 'could not reserve the SDK installation directory'
    lock=${target}.lock
    if [ -e "${target}" ] || [ -L "${target}" ]; then
        fail 'the existing SDK installation directory is occupied'
    fi
    scratch=$(mktemp -d "${parent}/.sdk.XXXXXXXX") || fail 'could not stage the SDK download'
fi

base=https://builds.dotnet.microsoft.com/dotnet
channel=$(printf '%s\n' "${sdk}" | cut -d. -f1,2)
metadata=${scratch}/releases.json
download "${base}/release-metadata/${channel}/releases.json" "${metadata}" 60 16777216
asset=$(jq -ec --arg version "${sdk}" --arg rid "${rid}" --arg name "dotnet-sdk-${rid}.${extension}" '
    [.releases[] | (.sdks[]?, .sdk?) | select(.version == $version) | .files[]?
        | select(.rid == $rid and .name == $name) | {url, hash}]
    | unique | if length == 1 then .[0] else empty end
    ' "${metadata}") || fail "official release metadata has no unique ${sdk} SDK archive for ${rid}"
url=$(printf '%s\n' "${asset}" | jq -er '.url | strings') || fail 'release metadata has no SDK download URL'
expected_url=${base}/Sdk/${sdk}/dotnet-sdk-${sdk}-${rid}.${extension}
[ "${url}" = "${expected_url}" ] || fail 'Unexpected SDK download URL'
expected_hash=$(printf '%s\n' "${asset}" | jq -er '.hash | strings | select(test("\\A[0-9a-fA-F]{128}\\z")) | ascii_downcase') ||
    fail 'release metadata has no valid SHA-512 checksum'

archive=${scratch}/sdk.${extension}
download "${url}" "${archive}" 1200 2147483648
if command -v sha512sum >/dev/null 2>&1; then
    hash_line=$(sha512sum < "${archive}") || fail 'could not hash the SDK archive'
elif command -v shasum >/dev/null 2>&1; then
    hash_line=$(shasum -a 512 < "${archive}") || fail 'could not hash the SDK archive'
else
    fail 'SHA-512 verification requires sha512sum or shasum'
fi
actual_hash=$(printf '%s\n' "${hash_line}" | awk '{ print $1 }')
[ "${actual_hash}" = "${expected_hash}" ] || fail "SHA-512 verification failed for .NET SDK ${sdk}"

payload=${scratch}/extracted
mkdir -- "${payload}"
case "${extension}" in
    tar.gz) tar --extract --gzip --file "${archive}" --directory "${payload}" || fail 'Failed to extract the verified .NET SDK archive' ;;
    zip) unzip -q "${archive}" -d "${payload}" || fail 'Failed to extract the verified .NET SDK archive' ;;
    *) fail 'unsupported .NET SDK archive type' ;;
esac
installed=false
if [ -f "${payload}/sdk/${sdk}/dotnet.dll" ] && [ -x "${payload}/${host}" ]; then
    check_installed "${payload}/${host}"
fi
[ "${installed}" = true ] || fail "the verified archive does not contain .NET SDK ${sdk}"

if [ -z "${install_dir}" ]; then
    mv -- "${payload}" "${target}"
    printf 'Installed SDK %s at %s.\n' "${sdk}" "${target}"
    exit 0
fi
if cp --help 2>&1 | grep -Fq -- '--update[='; then
    cp -R --update=none "${payload}/." "${install_dir}/"
else
    cp -R -n "${payload}/." "${install_dir}/"
fi
[ -f "${install_dir}/sdk/${sdk}/dotnet.dll" ] || fail "failed to install .NET SDK ${sdk}"
printf 'Installed SDK %s side by side in %s.\n' "${sdk}" "${install_dir}"
