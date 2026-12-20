# Profiles

Profiles are JSON files with `id`, `name`, `version`, `description`, `riskLevel`, `applications`, `settings`, and `protectedComponents`. Risk must be SAFE, ADVANCED or EXPERIMENTAL. Profile IDs use letters, digits, dot, underscore and hyphen. Unknown or malformed profiles cannot enter dry-run. External profiles remain untrusted; do not add destructive entries. Currently `applications` is validation metadata only and no customizations are applied.
