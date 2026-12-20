# Architecture

- `YnixOS.Core`: serializable domain records and deterministic profile policy validation. No Windows APIs.
- `YnixOS.Engine`: profile loading, read-only ISO sampling and dry-run planning. DISM/ADK mutation orchestration is not present yet.
- `YnixOS.CLI`: command-line entry point for tool detection, profile validation, ISO sampling and dry-run.
- `YnixOS.App`: WPF desktop shell. Current UI reports detected tools and implementation status; no decorative actions.
- `YnixOS.Tests`: isolated unit tests with no ISO dependency.

Future modules should isolate process invocation behind typed argument builders and interfaces. Mount operations need a workspace lock, cancellation, timeout, finally-based discard/unmount, structured logs and explicit confirmation before destructive actions.
