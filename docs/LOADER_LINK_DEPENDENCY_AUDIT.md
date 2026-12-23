# Tiramisu PE loader dependency audit

Branch: integration/tiramisu-uwp-unification
Pinned Tiramisu source: 6795ac4c6f7baad1d9455dadd1f61b7b38fe8ff9

## Current failure

The UWP bridge compiles XPlayRuntime.cpp and pe_loader.cpp, but the link fails with 29 unresolved TRT symbols. This is not a set of 29 independent defects: pe_loader.cpp is only one translation unit in the loader/runtime subsystem.

## Direct providers for the unresolved symbols

| Symbols | Provider |
|---|---|
| trt_module_route, trt_resolver_default, trt_resolve_module, trt_stub_thunk | src/trt/module_table.cpp |
| trt_images_find/count/nth/handle/name/synthetic_handle/synth_name, trt_runtime_depot_has_source, trt_runtime_resolver, trt_runtime_find_dll, trt_resolve_full | src/trt/images.cpp |
| trt_apiset_target | src/trt/apiset.cpp |
| trt_core_set_backend, trt_core_backend, trt_core_log, trt_thunk_make_ext | src/trt/thunk.cpp |
| trt_dynamic_synthesize_api, trt_dynamic_honest_fail_return | src/trt/dynamic_api.cpp |
| trt_mem_budget_charge/discharge_* | src/trt/bridge_membudget.cpp |
| trt_GetCurrentThreadId, trt_failed_gpa_record, trt_RaiseException | src/trt/bridge_kernel32.cpp |

## Important transitive dependencies

- module_table.cpp also uses images, API-set routing, PE export lookup, dynamic API synthesis, delay-load support, and runtime search-path state.
- images.cpp owns runtime initialization, module/image registries, DLL lookup, and resolver state. It also references PE32 support, PE exports, tracing, crypto/NTDLL bridge helpers, and runtime-depot metadata.
- bridge_membudget.cpp is not a standalone four-function library: its reset path calls CRT and guest-VA cleanup functions, and it calls the guest SetLastError bridge.
- bridge_kernel32.cpp is a large API bridge, not a tiny provider file. It includes many other bridge headers and contains platform-specific code. Pulling it into an MSVC UWP DLL without a separate compatibility audit is unsafe.
- The pinned Tiramisu host build uses a curated, much larger TRT source set and its clang-cl/UWP build wrapper. Its source list is evidence of the real dependency closure, not a list that can be copied blindly into this smaller MSVC DLL target.

## Integration requirements before calling trt_map_pe

1. Compile/link the minimal loader core and its audited dependencies as a coherent unit; do not add placeholder definitions merely to silence LNK2019.
2. Initialize the TRT backend and runtime state before mapping. The current probe's zero-initialized trt_resolver is not a valid substitute for resolver initialization.
3. Supply UWP-safe implementations for platform services (thread ID, exception propagation, diagnostics, memory accounting) or bring in their real TRT bridge providers after compatibility review.
4. Preserve W^X: writable+executable mappings remain rejected; mapping/sealing/unmapping must be covered by a native fixture test.
5. Keep the result classified as a load-only probe. A mapped and sealed PE is not proof that TLS, imports, DllMain, guest execution, graphics, audio, or input work.

## Next implementation sequence

- Build a source/dependency manifest for the loader core from the pinned commit.
- Separate portable loader/core sources from desktop- or host-lifecycle-specific bridge code.
- Implement and test the small UWP platform-service adapter with real semantics and bounded accounting.
- Link the core as one tested unit, then initialize its resolver/runtime and run the native fixture test.
- Only after that, expand to imports, DLL loading, guest lifecycle, and execution.

No Tiramisu source repository or submodule gitlink is modified by this audit.
