# Definition of Done and Contribution Convention

## Branch naming

- `feature/<scope>`
- `fix/<scope>`
- `docs/<scope>`
- `test/<scope>`

## PR requirements

- One PR per focused change.
- PR description states what changed, how it was tested, and any known gaps.
- Update docs when an endpoint, entity, config value, or run instruction changes.

## A change is done when

- Code or docs build/checks relevant to the change pass.
- The diff stays inside the declared scope.
- No secrets are committed.
- Documentation matches the implemented behavior.
