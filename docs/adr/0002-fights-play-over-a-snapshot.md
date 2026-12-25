# Fights in the 3D view play over a snapshot

A fight starts where the party stands, with no map load or loading screen (owner, 2026-10-10). DD2's live fighters
are drawn over a frozen snapshot of the 3D frame, not inside a live 3D scene. On 2026-11-22 the owner kept the snapshot
for the 3D remodel and ruled out a live 3D arena behind fights.

## Consequences

- The snapshot must show the party's settled view: the room's fixed frame, or the corridor frame centred on the
  fight's square. Otherwise the view jumps when the fight ends.
- Anything animated in the scene (Shroud water, haze) is frozen during the fight, apart from the atmosphere effects
  drawn over it.
