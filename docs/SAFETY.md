# Safety and limitations

This foundation does not modify Windows images, registry hives, policies or source ISOs. Its dry-run report is a plan only. Profile protection currently rejects exact protected names in `applications`; this is not a complete component catalog or compatibility engine. The ISO inspector samples the first MiB, so missing file-name/boot markers are inconclusive. It does not identify editions, architecture, servicing compatibility or prove bootability. Do not use the output as a release validation.

Use authorized Windows media, isolated workspaces, elevated privileges only for future DISM steps, and a separate output path. Defender, Firewall, Secure Boot, servicing, update and licensing mechanisms must remain protected.
