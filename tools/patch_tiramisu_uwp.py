#!/usr/bin/env python3
"""Apply release-specific MSVC/UWP shims to the CI checkout of Tiramisu v0.2.54.0.

The upstream submodule is never modified in Git; only the ephemeral Actions
working copy is patched. Each transformation is checked against the release
source so upstream drift fails with a useful message.
"""
from pathlib import Path

ROOT = Path("Tiramisu")


def read(rel):
    path = ROOT / rel
    if not path.is_file():
        raise SystemExit(f"Missing Tiramisu source: {path}")
    return path, path.read_text(encoding="utf-8")


def write_if_changed(path, before, after, label):
    if before != after:
        path.write_text(after, encoding="utf-8", newline="\n")
        print(f"Applied: {label}")


# PE loader: prevent Windows min/max macros from leaking into STL headers.
path, source = read("src/trt/pe_loader.cpp")
original = source
if "#define NOMINMAX" not in source:
    marker = '#include "trt.h"'
    if marker not in source:
        raise SystemExit("pe_loader.cpp: trt.h include anchor not found")
    source = source.replace(
        marker,
        "#ifndef NOMINMAX\n#define NOMINMAX\n#endif\n" + marker,
        1,
    )

# MSVC emits C4996 for strncpy under /WX. Keep the same bounded-copy behavior
# without relying on the MSVC-only strncpy_s API (Linux tests use this file too).
old_copy = """    strncpy(img->last_detail, detail, sizeof(img->last_detail) - 1);
    img->last_detail[sizeof(img->last_detail) - 1] = 0;"""
new_copy = """    const size_t detail_len = strlen(detail);
    const size_t copy_len = detail_len < sizeof(img->last_detail) - 1
                                ? detail_len : sizeof(img->last_detail) - 1;
    memcpy(img->last_detail, detail, copy_len);
    img->last_detail[copy_len] = 0;"""
if old_copy in source:
    source = source.replace(old_copy, new_copy, 1)
elif new_copy not in source:
    raise SystemExit("pe_loader.cpp: bounded last_detail copy changed unexpectedly")

# UWP AppContainer does not expose desktop process-module enumeration APIs.
# Keep PEB/TLS setup; omit only optional enumeration of host-loaded modules.
enum_start = "  using enum_modules = BOOL (WINAPI*)(HANDLE, HMODULE*, DWORD, LPDWORD);"
enum_end = """  for (const auto* name : fallback_modules)
    bind_native_module_tls(GetModuleHandleW(name), native, guest);"""
if enum_start in source:
    start = source.index(enum_start)
    end = source.find(enum_end, start)
    if end < 0:
        raise SystemExit("pe_loader.cpp: TLS fallback-module block not found")
    end += len(enum_end)
    source = source[:start] + (
        "#if !defined(WINAPI_FAMILY_APP) || "
        "(WINAPI_FAMILY != WINAPI_FAMILY_APP)\n" +
        source[start:end] + "\n#endif" + source[end:]
    )
elif "GetModuleHandleW" in source and "WINAPI_FAMILY != WINAPI_FAMILY_APP" not in source:
    raise SystemExit("pe_loader.cpp: desktop TLS enumeration is not guarded")

write_if_changed(path, original, source, "PE loader MSVC/UWP compatibility")

# VFS spinlock: replace GCC atomics only for MSVC; retain acquire/release
# atomics for Clang/GCC builds and offline tests.
path, source = read("src/trt/vfs.cpp")
original = source
if "#include <windows.h>" not in source:
    marker = '#include "trt.h"'
    if marker not in source:
        raise SystemExit("vfs.cpp: trt.h include anchor not found")
    source = source.replace(
        marker,
        marker + "\n#if defined(_WIN32)\n#include <windows.h>\n#endif",
        1,
    )
old_lock = """volatile long g_vfs_lock_word = 0;
void vfs_lock(void) {
  while (__atomic_exchange_n(&g_vfs_lock_word, 1, __ATOMIC_ACQUIRE) != 0) {}
}
void vfs_unlock(void) {
  __atomic_store_n(&g_vfs_lock_word, 0, __ATOMIC_RELEASE);
}"""
new_lock = """volatile long g_vfs_lock_word = 0;
void vfs_lock(void) {
#if defined(_MSC_VER)
  while (InterlockedExchange(&g_vfs_lock_word, 1) != 0) {}
#else
  while (__atomic_exchange_n(&g_vfs_lock_word, 1, __ATOMIC_ACQUIRE) != 0) {}
#endif
}
void vfs_unlock(void) {
#if defined(_MSC_VER)
  InterlockedExchange(&g_vfs_lock_word, 0);
#else
  __atomic_store_n(&g_vfs_lock_word, 0, __ATOMIC_RELEASE);
#endif
}"""
if old_lock in source:
    source = source.replace(old_lock, new_lock, 1)
elif new_lock not in source:
    raise SystemExit("vfs.cpp: lock implementation changed unexpectedly")
write_if_changed(path, original, source, "VFS MSVC Interlocked lock")

# Ensure the PE32 cdecl runner exports the C ABI expected by XPlayRuntime.
path, source = read("src/trt/x86_image.cpp")
original = source
old_decl = "int trt_x86_run_cdecl(trt_image* img, u32 entry_va, const u32 args[3],"
new_decl = 'extern "C" int trt_x86_run_cdecl(trt_image* img, u32 entry_va, const u32 args[3],'
if old_decl in source:
    source = source.replace(old_decl, new_decl, 1)
elif new_decl not in source:
    raise SystemExit("x86_image.cpp: cdecl runner declaration changed unexpectedly")
write_if_changed(path, original, source, "x86 cdecl C ABI")

print("Tiramisu v0.2.54.0 UWP compatibility patch completed.")
