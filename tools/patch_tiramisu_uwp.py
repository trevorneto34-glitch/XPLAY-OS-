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
void* trt_pfn_dli_notify_hook2 = nullptr;
void* trt_pfn_dli_failure_hook2 = nullptr;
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
