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

# PE32 guest memory: use AppContainer-compatible reservation/commit APIs on
# Windows, and commit pages only when x86_mem_commit() asks for them. The
# previous implementation committed the full 4 GiB reservation immediately,
# which needlessly charged the process commit limit before the guest touched
# any pages. This keeps the guest VA layout while making physical commitment
# demand-driven on both Windows and Linux.
path, source = read("src/trt/x86_exec.cpp")
original = source
old_alloc = """static void* xg_reserve4g(size_t size) {
    return VirtualAlloc(nullptr, size, MEM_RESERVE, PAGE_NOACCESS);
}
static int xg_commit_pages(void* base, size_t off, size_t size) {
    return VirtualAlloc((char*)base + off, size, MEM_COMMIT, PAGE_READWRITE) ? 0 : -1;
}"""
new_alloc = """static void* xg_reserve4g(size_t size) {
    return VirtualAllocFromApp(nullptr, size, MEM_RESERVE, PAGE_NOACCESS);
}
static int xg_commit_pages(void* base, size_t off, size_t size) {
    return VirtualAllocFromApp((char*)base + off, size, MEM_COMMIT, PAGE_READWRITE) ? 0 : -1;
}"""
if old_alloc in source:
    source = source.replace(old_alloc, new_alloc, 1)
elif new_alloc not in source:
    raise SystemExit("x86_exec.cpp: Windows 4GB allocation backend changed unexpectedly")
old_eager = """    // Commit the entire 4 GB reservation up front so that guest writes (and
    // host bridges writing through guest pointers) never SIGSEGV on an
    // uncommitted page. mprotect on the whole range is a single syscall and
    // allocates no physical memory (pages are demand-zeroed by the kernel).
    if (xg_commit_pages(ctx->mem.base, 0, (size_t)X86_PAGE_COUNT * X86_PAGE_SIZE) != 0)
        return -1;
    // Mark every page as committed in the bitmap.
    for (size_t i = 0; i < sizeof(ctx->mem.map) / sizeof(ctx->mem.map[0]); i++)
        ctx->mem.map[i] = ~0ULL;
    ctx->mem.committed = (size_t)X86_PAGE_COUNT * X86_PAGE_SIZE;"""
new_eager = """    // Keep the 4 GiB guest VA reservation sparse. x86_mem_commit() commits
    // only the pages actually touched by the loader, stack, TLS, or guest.
    // This avoids charging the process commit limit for the entire address
    // space before execution begins and works with AppContainer FromApp APIs.
    ctx->mem.committed = 0;"""
if old_eager in source:
    source = source.replace(old_eager, new_eager, 1)
elif new_eager not in source:
    raise SystemExit("x86_exec.cpp: eager 4GB commit block changed unexpectedly")
write_if_changed(path, original, source, "PE32 sparse 4GB guest memory with UWP FromApp allocation")

# PE32 bridge pointer arguments must commit their guest pages before a host
# API dereferences the translated pointer. The 4 GiB reservation is sparse,
# so translating a guest VA alone does not make its page writable.
path, source = read("src/trt/x86_bridge.cpp")
original = source
old_note = """    // NOTE: this only rejects a name running past 32K chars without NUL (or
    // past the 4 GB edge). It does NOT detect a bogus in-arena pointer:
    // xg_ensure_reserved commits the whole 4 GB arena up front, so any
    // in-arena VA reads as (empty) memory. The host-fault fix is the
    // ptr_mask translation below, not this check."""
new_note = """    // NOTE: the guest arena is sparse. This validates guest strings but
    // does not commit arbitrary pointer arguments; ptr-mask dispatch below
    // commits target pages before translating guest VAs for host use."""
if old_note in source:
    source = source.replace(old_note, new_note, 1)
elif new_note not in source:
    raise SystemExit("x86_bridge.cpp: stale full-arena pointer note changed unexpectedly")
old_wide_ptr = """                if ((mask & (1u << slot)) && ctx->mem.base && v) {
                    // Guest VA -> host pointer into the contiguous 4GB reservation.
                    a[p] = (uint64_t)(uintptr_t)(ctx->mem.base + v);
                } else {"""
new_wide_ptr = """                if ((mask & (1u << slot)) && ctx->mem.base && v) {
                    size_t span = 1;
                    if (mod_eq(module, "kernel32") && slot == 0 &&
                        (sym_eq(symbol, "GetSystemTimeAsFileTime") ||
                         sym_eq(symbol, "GetSystemTimePreciseAsFileTime")))
                        span = sizeof(uint64_t);
                    if (x86_mem_commit(ctx, v, span) != 0) {
                        ctx->execution = X86_EXEC_MEMORY;
                        if (ctx->log) ctx->log("x86_bridge: failed to commit guest pointer");
                        return 0;
                    }
                    // Guest VA -> committed host page inside the 4GB reservation.
                    a[p] = (uint64_t)(uintptr_t)(ctx->mem.base + v);
                } else {"""
if old_wide_ptr in source:
    source = source.replace(old_wide_ptr, new_wide_ptr, 1)
elif new_wide_ptr not in source:
    raise SystemExit("x86_bridge.cpp: wide pointer conversion anchor changed")
old_plain_ptr = """            if (i < nargs && (mask & (1u << i)) && ctx->mem.base && v) {
                // Guest VA -> host pointer into the contiguous 4GB reservation.
                a[i] = (uint64_t)(uintptr_t)(ctx->mem.base + v);
            } else {"""
new_plain_ptr = """            if (i < nargs && (mask & (1u << i)) && ctx->mem.base && v) {
                size_t span = 1;
                if (mod_eq(module, "kernel32") && i == 0 &&
                    (sym_eq(symbol, "GetSystemTimeAsFileTime") ||
                     sym_eq(symbol, "GetSystemTimePreciseAsFileTime")))
                    span = sizeof(uint64_t);
                if (x86_mem_commit(ctx, v, span) != 0) {
                    ctx->execution = X86_EXEC_MEMORY;
                    if (ctx->log) ctx->log("x86_bridge: failed to commit guest pointer");
                    return 0;
                }
                // Guest VA -> committed host page inside the 4GB reservation.
                a[i] = (uint64_t)(uintptr_t)(ctx->mem.base + v);
            } else {"""
if old_plain_ptr in source:
    source = source.replace(old_plain_ptr, new_plain_ptr, 1)
elif new_plain_ptr not in source:
    raise SystemExit("x86_bridge.cpp: pointer conversion anchor changed")
write_if_changed(path, original, source, "commit sparse guest pages before host pointer bridges")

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


# WinePort BeginPaint test must provide the full x64 PAINTSTRUCT size.
# The upstream bridge writes 72 bytes; the fixture's former 64-byte buffer
# caused an AddressSanitizer stack-buffer-overflow before the assertions ran.
path, source = read("tests/test_user32_wineport.cpp")
original = source
old_paint = "    u8 ps[64] = {};"
new_paint = "    u8 ps[72] = {};"
paint_count = source.count(old_paint)
if paint_count:
    source = source.replace(old_paint, new_paint)
elif source.count(new_paint) < 2:
    raise SystemExit("test_user32_wineport.cpp: expected both BeginPaint buffers to be 72 bytes")
print(f"Adjusted {paint_count} WinePort BeginPaint test buffers")
write_if_changed(path, original, source, "WinePort BeginPaint x64 PAINTSTRUCT test buffer")

# x86 parity: MSVC has no __builtin_popcount. Fold the low byte and use a
# 16-bit parity lookup constant; this is compiler-independent.
path, source = read("src/trt/x86_32.cpp")
original = source
old_parity = "bool parity_even(u32 v) { return (__builtin_popcount(v & 0xffu) & 1) == 0; }"
new_parity = """bool parity_even(u32 v) {
  v ^= v >> 4;
  v &= 0x0fu;
  return ((0x6996u >> v) & 1u) == 0;
}"""
if old_parity in source:
    source = source.replace(old_parity, new_parity, 1)
elif new_parity not in source:
    raise SystemExit("x86_32.cpp: parity implementation changed unexpectedly")
write_if_changed(path, original, source, "portable x86 parity")

# Audio getter's public ABI is void-returning. Bridge the int-returning host
# callback through a correctly typed void trampoline instead of casting it.
path, source = read("src/trt/bridge_audio.cpp")
original = source
old_end = """trt_audio_voice_submit_fn g_voice_hook = nullptr;
void* g_voice_user = nullptr;

} // namespace"""
new_end = """trt_audio_voice_submit_fn g_voice_hook = nullptr;
void* g_voice_user = nullptr;

void trt_audio_submit_void_trampoline(const void* pcm, u32 bytes, u32 rate,
                                      u32 channels, u32 bytes_per_sample,
                                      void* user) {
  if (g_hooks.submit)
    (void)g_hooks.submit(pcm, bytes, rate, channels, bytes_per_sample,
                         user ? user : g_hooks.user);
}

} // namespace"""
if old_end in source:
    source = source.replace(old_end, new_end, 1)
old_get = """  if (submit) *submit = (void (*)(const void*, u32, u32, u32, u32, void*))g_hooks.submit;
  if (user) *user = g_hooks.user;"""
new_get = """  if (submit) *submit = g_hooks.submit ? trt_audio_submit_void_trampoline : nullptr;
  if (user) *user = g_hooks.user;"""
if old_get in source:
    source = source.replace(old_get, new_get, 1)
elif new_get not in source:
    raise SystemExit("bridge_audio.cpp: audio hook getter changed unexpectedly")
write_if_changed(path, original, source, "audio hook ABI-safe trampoline")

# DirectSound can use either its int-returning explicitly bound sink or the
# legacy void hook. Keep the two signatures separate; never cast function types.
path, source = read("src/trt/bridge_dsound.cpp")
original = source
old_globals = """int (*g_submit)(const void* pcm, u32 bytes, u32 rate, u32 channels,
                u32 bytes_per_sample, void* user) = nullptr;
void* g_submit_user = nullptr;"""
new_globals = """int (*g_submit)(const void* pcm, u32 bytes, u32 rate, u32 channels,
                u32 bytes_per_sample, void* user) = nullptr;
void (*g_legacy_submit)(const void* pcm, u32 bytes, u32 rate, u32 channels,
                        u32 bytes_per_sample, void* user) = nullptr;
void* g_submit_user = nullptr;"""
if old_globals in source:
    source = source.replace(old_globals, new_globals, 1)
old_emit = """  if (!g_submit) {
    void (*fn)(const void*, u32, u32, u32, u32, void*) = nullptr;
    trt_audio_get_hooks(&fn, &g_submit_user);
    g_submit = (int (*)(const void*, u32, u32, u32, u32, void*))fn;
  }
  if (g_submit) g_submit(pcm, bytes, rate, channels, bps, g_submit_user);"""
new_emit = """  if (!g_submit && !g_legacy_submit)
    trt_audio_get_hooks(&g_legacy_submit, &g_submit_user);
  if (g_submit)
    (void)g_submit(pcm, bytes, rate, channels, bps, g_submit_user);
  else if (g_legacy_submit)
    g_legacy_submit(pcm, bytes, rate, channels, bps, g_submit_user);"""
if old_emit in source:
    source = source.replace(old_emit, new_emit, 1)
elif new_emit not in source:
    raise SystemExit("bridge_dsound.cpp: sink dispatch changed unexpectedly")
write_if_changed(path, original, source, "DirectSound audio hook ABI-safe dispatch")

# The upstream execution test creates stack x86_context fixtures with
# indeterminate scalar members. x86_cpu_init() intentionally preserves the
# prior memory base/log and destroys the prior stop_flag, so fixtures must be
# value-initialized before their first call. Patch only the ephemeral CI copy.
path, source = read("tests/test_x86_exec.cpp")
original = source
old_fixture = "        x86_context c;\n        setup(&c);"
new_fixture = "        x86_context c{};\n        setup(&c);"
if old_fixture in source:
    source = source.replace(old_fixture, new_fixture)
elif "        x86_context c{};\n        setup(&c);" not in source:
    raise SystemExit("test_x86_exec.cpp: context fixture initialization anchor changed")
write_if_changed(path, original, source, "zero-initialize x86 execution test contexts")

# The game-shaped guest owns the block returned by GetEnvironmentStringsW.
# Windows requires FreeEnvironmentStringsW; without it this fixture leaks one
# allocation and LeakSanitizer correctly fails test_game_boot. Patch both the
# guest import/use and the host resolver thunk in the ephemeral test checkout.
path, source = read("src/guest/guest_game.c")
original = source
old_import = "__attribute__((dllimport)) const u16* GSTD GetEnvironmentStringsW(void);"
new_import = old_import + "\n__attribute__((dllimport)) int GSTD FreeEnvironmentStringsW(const u16* block);"
if old_import in source:
    source = source.replace(old_import, new_import, 1)
elif new_import not in source:
    raise SystemExit("guest_game.c: environment import anchor changed")
old_scan_end = """    if (p[0] == 0 && p[1] == 0) break;  // end of the block
  }

  // 6. module path must be the Z:\\ virtual drive"""
new_scan_end = """    if (p[0] == 0 && p[1] == 0) break;  // end of the block
  }
  if (env) FreeEnvironmentStringsW(env);

  // 6. module path must be the Z:\\ virtual drive"""
if old_scan_end in source:
    source = source.replace(old_scan_end, new_scan_end, 1)
elif new_scan_end not in source:
    raise SystemExit("guest_game.c: environment scan cleanup anchor changed")
write_if_changed(path, original, source, "free guest environment block after inspection")

path, source = read("tests/test_game_boot.cpp")
original = source
old_decl = "const u16* TRT_STDCALL trt_GetEnvironmentStringsW();"
new_decl = old_decl + "\nint TRT_STDCALL trt_FreeEnvironmentStringsW(const u16*);"
if old_decl in source:
    source = source.replace(old_decl, new_decl, 1)
elif new_decl not in source:
    raise SystemExit("test_game_boot.cpp: environment bridge declaration changed")
old_thunk = '      {"GetEnvironmentStringsW", (void*)&trt_GetEnvironmentStringsW},'
new_thunk = old_thunk + '\n      {"FreeEnvironmentStringsW", (void*)&trt_FreeEnvironmentStringsW},'
if old_thunk in source:
    source = source.replace(old_thunk, new_thunk, 1)
elif new_thunk not in source:
    raise SystemExit("test_game_boot.cpp: environment resolver thunk changed")
write_if_changed(path, original, source, "wire FreeEnvironmentStringsW into game boot fixture")

# The game-shaped PE links its kernel32 imports against this test .def file.
# Export FreeEnvironmentStringsW here as well as registering the runtime thunk
# above; otherwise lld-link cannot produce guest_game.exe before the host
# resolver ever gets a chance to bind the symbol at load time.
path, source = read("src/guest/kernel32.def")
original = source
if "FreeEnvironmentStringsW" not in source:
    anchor = "    GetEnvironmentStringsW"
    if anchor not in source:
        raise SystemExit("kernel32.def: GetEnvironmentStringsW export anchor changed")
    source = source.replace(anchor, anchor + "\\n    FreeEnvironmentStringsW", 1)
write_if_changed(path, original, source, "export FreeEnvironmentStringsW for game-shaped guest link")

# Instrument the Linux host-side offline suite (including libtrt itself) with
# AddressSanitizer. Keep Windows-targeted guest PE compilation untouched.
path, source = read("tools/build-test.sh")
original = source
host_flags = {
    "clang++ -std=c++20 -O2": "clang++ -std=c++20 -O1 -g -fsanitize=address -fno-omit-frame-pointer",
    "clang++ -O2 -Wall": "clang++ -O1 -g -fsanitize=address -fno-omit-frame-pointer -Wall",
    "clang -std=gnu11 -O2": "clang -std=gnu11 -O1 -g -fsanitize=address -fno-omit-frame-pointer",
    "clang -O2 -Wall": "clang -O1 -g -fsanitize=address -fno-omit-frame-pointer -Wall",
}
for old, new in host_flags.items():
    source = source.replace(old, new)

# The fixed-base PE fixture normally uses 0x140000000, which lies inside
# ASan's reserved shadow gap. Move only this test fixture to a high canonical
# user-space address outside that gap so MAP_FIXED_NOREPLACE can honor it.
old_fixed_base = "/FIXED /BASE:0x140000000 /OUT:\"$out/guest_hello_fixed.exe\""
new_fixed_base = "/FIXED /BASE:0x600000000000 /OUT:\"$out/guest_hello_fixed.exe\""
if old_fixed_base in source:
    source = source.replace(old_fixed_base, new_fixed_base, 1)
elif new_fixed_base not in source:
    raise SystemExit("build-test.sh: fixed-base PE fixture anchor changed")
# x86 execution fixtures retain per-context JIT caches until process exit.
# Disable only LeakSanitizer for this test; AddressSanitizer's memory safety
# checks remain enabled. Match the standalone command line, never the -o path.
import re
pattern = r'(?m)^(\s*)"\$out/test_x86_exec"(\s*(?:#.*)?)$'
source, count = re.subn(
    pattern,
    r'\1ASAN_OPTIONS="${ASAN_OPTIONS:+$ASAN_OPTIONS:}detect_leaks=0" "$out/test_x86_exec"\2',
    source,
    count=1,
)
if count != 1:
    raise SystemExit("build-test.sh: standalone test_x86_exec command anchor changed")
write_if_changed(path, original, source, "ASan instrumentation, shadow-safe fixture, and scoped x86 JIT leak policy")

print("Tiramisu v0.2.54.0 UWP compatibility patch completed.")