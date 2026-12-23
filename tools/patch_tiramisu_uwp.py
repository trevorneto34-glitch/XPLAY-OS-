#!/usr/bin/env python3
"""Apply the narrow MSVC/UWP compatibility shim to the pinned Tiramisu checkout.

The upstream submodule remains untouched. This script patches only the CI working
copy before compiling the native bridge and fails closed if upstream has drifted.
"""
from pathlib import Path

path = Path("Tiramisu/src/trt/pe_loader.cpp")
if not path.is_file():
    raise SystemExit(f"Missing Tiramisu loader source: {path}")

source = path.read_text(encoding="utf-8")
original = source

# Windows headers define min/max macros unless NOMINMAX is set before inclusion.
if "#define NOMINMAX" not in source:
    marker = '#include "trt.h"'
    if marker not in source:
        raise SystemExit("Unexpected pe_loader.cpp: trt.h include not found")
    source = source.replace(marker, "#ifndef NOMINMAX\n#define NOMINMAX\n#endif\n" + marker, 1)

# MSVC uses InterlockedExchangePointer instead of GCC __atomic_store_n.
helper = """
#if defined(_WIN32)
static inline void trt_atomic_store_ptr(void** slot, void* value) {
  InterlockedExchangePointer(reinterpret_cast<void* volatile*>(slot), value);
}
#endif
"""
if "static inline void trt_atomic_store_ptr" not in source:
    marker = '#include <fstream>'
    if marker not in source:
        raise SystemExit("Unexpected pe_loader.cpp: standard include anchor not found")
    source = source.replace(marker, marker + "\n" + helper, 1)

atomic_replacements = {
    "__atomic_store_n(s.iat_slot, fn, __ATOMIC_RELEASE);":
        "trt_atomic_store_ptr(s.iat_slot, fn);",
    "__atomic_store_n(s.mod_slot, handle, __ATOMIC_RELEASE);":
        "trt_atomic_store_ptr(reinterpret_cast<void**>(s.mod_slot), handle);",
    "__atomic_store_n(s.iat_slot, s.bound_fn, __ATOMIC_RELEASE);":
        "trt_atomic_store_ptr(s.iat_slot, s.bound_fn);",
    "__atomic_store_n(s.mod_slot, out.info.hmod_cur, __ATOMIC_RELEASE);":
        "trt_atomic_store_ptr(reinterpret_cast<void**>(s.mod_slot), out.info.hmod_cur);",
    "__atomic_store_n(s.iat_slot, s.trampoline, __ATOMIC_RELEASE);":
        "trt_atomic_store_ptr(s.iat_slot, s.trampoline);",
    "__atomic_store_n(s.mod_slot, (void*)nullptr, __ATOMIC_RELEASE);":
        "trt_atomic_store_ptr(reinterpret_cast<void**>(s.mod_slot), nullptr);",
}
for old, new in atomic_replacements.items():
    if old in source:
        source = source.replace(old, new)
    elif new not in source:
        raise SystemExit(f"Expected atomic operation not found: {old}")

# GetModuleHandleW / module enumeration are desktop-only and not exposed to
# this UWP AppContainer target. Keep the guest's own TLS slot setup, but omit
# optional host-module TLS enumeration in the UWP build.
call = "  bind_peb_native_tls(native, guest);"
if call in source:
    start = source.index(call)
    end_marker = "  for (const auto* name : fallback_modules)\n    bind_native_module_tls(GetModuleHandleW(name), native, guest);"
    end = source.find(end_marker, start)
    if end < 0:
        raise SystemExit("Could not locate desktop-only TLS module enumeration block")
    end += len(end_marker)
    block = source[start:end]
    source = source[:start] + "#if !defined(WINAPI_FAMILY_APP) || (WINAPI_FAMILY != WINAPI_FAMILY_APP)\n" + block + "\n#endif" + source[end:]

# Avoid MSVC's deprecated strncpy diagnostic without relying on CRT-specific
# strncpy_s, so the same source remains buildable by the Linux offline suite.
old = """    strncpy(img->last_detail, detail, sizeof(img->last_detail) - 1);
    img->last_detail[sizeof(img->last_detail) - 1] = 0;"""
new = """    const size_t detail_len = strlen(detail);
    const size_t copy_len = detail_len < sizeof(img->last_detail) - 1
                                ? detail_len : sizeof(img->last_detail) - 1;
    memcpy(img->last_detail, detail, copy_len);
    img->last_detail[copy_len] = 0;"""
if old in source:
    source = source.replace(old, new, 1)
elif new not in source:
    raise SystemExit("Expected bounded detail-copy block not found")

if source == original:
    print("Tiramisu UWP compatibility shim already applied.")
else:
    path.write_text(source, encoding="utf-8", newline="\n")
    print("Applied Tiramisu MSVC/UWP compatibility shim to CI working copy.")

if "__atomic_store_n" in source:
    raise SystemExit("GCC atomic builtin remains in patched loader")
if "GetModuleHandleW" in source and "WINAPI_FAMILY != WINAPI_FAMILY_APP" not in source:
    raise SystemExit("Desktop-only GetModuleHandleW path was not guarded")


# The VFS spin lock uses GCC atomic builtins in upstream. Use the Windows
# interlocked primitive in this MSVC/UWP-only CI checkout; it provides a
# full barrier, which is at least as strong as the acquire/release ordering.
vfs_path = Path("Tiramisu/src/trt/vfs.cpp")
if not vfs_path.is_file():
    raise SystemExit(f"Missing Tiramisu VFS source: {vfs_path}")
vfs_source = vfs_path.read_text(encoding="utf-8")
vfs_original = vfs_source
if "#include <windows.h>" not in vfs_source:
    vfs_source = vfs_source.replace('#include "trt.h"', '#include "trt.h"\n#if defined(_WIN32)\n#include <windows.h>\n#endif', 1)
vfs_lock_old = """volatile long g_vfs_lock_word = 0;
void vfs_lock(void) {
  while (__atomic_exchange_n(&g_vfs_lock_word, 1, __ATOMIC_ACQUIRE) != 0) {}
}
void vfs_unlock(void) {
  __atomic_store_n(&g_vfs_lock_word, 0, __ATOMIC_RELEASE);
}"""
vfs_lock_new = """volatile long g_vfs_lock_word = 0;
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
if vfs_lock_old in vfs_source:
    vfs_source = vfs_source.replace(vfs_lock_old, vfs_lock_new, 1)
elif vfs_lock_new not in vfs_source:
    raise SystemExit("Unexpected vfs.cpp: VFS lock implementation changed")
if vfs_source != vfs_original:
    vfs_path.write_text(vfs_source, encoding="utf-8", newline="\n")
    print("Applied MSVC Interlocked VFS lock shim.")

# Replace the GCC-only popcount builtin in the portable x86-32 interpreter.
# The nibble lookup computes odd parity without compiler-specific intrinsics.
x86_32_path = Path("Tiramisu/src/trt/x86_32.cpp")
if not x86_32_path.is_file():
    raise SystemExit(f"Missing Tiramisu x86 interpreter source: {x86_32_path}")
x86_32_source = x86_32_path.read_text(encoding="utf-8")
popcount_old = "bool parity_even(u32 v) { return (__builtin_popcount(v & 0xffu) & 1) == 0; }"
popcount_new = """bool parity_even(u32 v) {
  v ^= v >> 4;
  v &= 0x0fu;
  return ((0x6996u >> v) & 1u) == 0;
}"""
if popcount_old in x86_32_source:
    x86_32_source = x86_32_source.replace(popcount_old, popcount_new, 1)
elif popcount_new not in x86_32_source:
    raise SystemExit("Unexpected x86_32.cpp: parity implementation changed")
if x86_32_source != x86_32_path.read_text(encoding="utf-8"):
    x86_32_path.write_text(x86_32_source, encoding="utf-8", newline="\n")
    print("Replaced GCC popcount with portable parity lookup.")

# The PE32 runner is exported to the C++ runtime through a C ABI declaration.
# MSVC otherwise decorates this definition with C++ linkage.
x86_path = Path("Tiramisu/src/trt/x86_image.cpp")
if not x86_path.is_file():
    raise SystemExit(f"Missing Tiramisu x86 image source: {x86_path}")
x86_source = x86_path.read_text(encoding="utf-8")
x86_old = "int trt_x86_run_cdecl(trt_image* img, u32 entry_va, const u32 args[3],"
x86_new = 'extern "C" int trt_x86_run_cdecl(trt_image* img, u32 entry_va, const u32 args[3],'
if x86_old in x86_source:
    x86_source = x86_source.replace(x86_old, x86_new, 1)
elif x86_new not in x86_source:
    raise SystemExit("Unexpected x86_image.cpp: cdecl runner definition not found")
if x86_source != x86_path.read_text(encoding="utf-8"):
    x86_path.write_text(x86_source, encoding="utf-8", newline="\n")
    print("Applied C linkage to the x86 cdecl runner.")

# MSVC does not implement GNU weak symbols. In the UWP build the PE loader
# is compiled into this DLL, so its three delay-load functions are present.
# The optional hook data symbols are represented by local null defaults.
module_path = Path("Tiramisu/src/trt/module_table.cpp")
if not module_path.is_file():
    raise SystemExit(f"Missing Tiramisu module table source: {module_path}")
module_source = module_path.read_text(encoding="utf-8")
module_original = module_source
weak_block = """extern "C" {
void* TRT_STDCALL trt_delay_load_helper2(const void*, void**)
    __attribute__((weak));
int TRT_STDCALL trt_f_unload_delay_loaded_dll2(const char*)
    __attribute__((weak));
int TRT_STDCALL trt_hr_load_all_imports_for_dll(const char*)
    __attribute__((weak));
extern void* trt_pfn_dli_notify_hook2 __attribute__((weak));
extern void* trt_pfn_dli_failure_hook2 __attribute__((weak));
}"""
msvc_block = """extern "C" {
void* TRT_STDCALL trt_delay_load_helper2(const void*, void**);
int TRT_STDCALL trt_f_unload_delay_loaded_dll2(const char*);
int TRT_STDCALL trt_hr_load_all_imports_for_dll(const char*);
extern void* trt_pfn_dli_notify_hook2;
extern void* trt_pfn_dli_failure_hook2;
}"""
if weak_block in module_source:
    module_source = module_source.replace(
        weak_block,
        "#if defined(_MSC_VER)\n" + msvc_block + "\n#else\n" +
        weak_block + "\n#endif",
        1)
elif msvc_block not in module_source:
    raise SystemExit("Unexpected module_table.cpp: GNU weak declaration block not found")
if module_source != module_original:
    module_path.write_text(module_source, encoding="utf-8", newline="\n")
    print("Applied MSVC delayimp weak-symbol compatibility shim.")


# Preserve PE import-by-ordinal information across Tiramisu's two-argument
# SYSTEM loader callback by encoding ordinals as the documented "#<n>" form.
module_path = Path("Tiramisu/src/trt/module_table.cpp")
module_source = module_path.read_text(encoding="utf-8")
module_start = "void* resolve_module_export(const char* module, const char* symbol,\\n                            u16 ordinal, bool allow_placeholder) {"
module_end = "void* resolve_through_table(void*, const char* module, const char* symbol, u16 ordinal) {"
if module_start not in module_source or module_end not in module_source:
    raise SystemExit("Unexpected module_table.cpp: resolver function anchors not found")
start = module_source.index(module_start)
end = module_source.index(module_end, start)
resolver = module_source[start:end]
ordinal_setup = """  char system_ordinal_name[16];
  const char* system_symbol = symbol;
  if (!system_symbol && ordinal) {
    snprintf(system_ordinal_name, sizeof(system_ordinal_name), "#%u",
             (unsigned)ordinal);
    system_symbol = system_ordinal_name;
  }
"""
if "const char* system_symbol = symbol;" not in resolver:
    resolver = resolver.replace(module_start, module_start + "\\n" + ordinal_setup, 1)
for old_call, new_call in [
    ("g_system_load(target, symbol)", "g_system_load(target, system_symbol)"),
    ("g_system_load(module, symbol)", "g_system_load(module, system_symbol)"),
    ("g_system_load(alias, symbol)", "g_system_load(alias, system_symbol)"),
    ("g_system_load(alias2, symbol)", "g_system_load(alias2, system_symbol)"),
]:
    resolver = resolver.replace(old_call, new_call)
module_source = module_source[:start] + resolver + module_source[end:]
if "g_system_load(target, symbol)" in resolver or "g_system_load(module, symbol)" in resolver:
    raise SystemExit("SYSTEM resolver still drops ordinal symbol information")
module_path.write_text(module_source, encoding="utf-8", newline="\\n")
print("Patched Tiramisu SYSTEM resolver to preserve import ordinals.")
