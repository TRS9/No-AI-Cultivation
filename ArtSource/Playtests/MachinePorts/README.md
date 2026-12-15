# Separate machine ports

Updated 14 machine prefabs with exclusive input/output sockets. Processing machines use opposite sides; containers use front/back. Extractors remain output-only. Splitter and merger markers match their three existing outlets.

Added bronze/iron fittings, jade throats and flow chevrons. Hardware is combined into three reusable mesh assets. Existing workshop models and materials are preserved. Pipe preview, pricing and placed runs share the directional endpoint routing. Legacy bidirectional markers fall back to opposite machine sides.

Validation: 2 directional-port Edit Mode tests and all 22 factory Play Mode tests passed. Protected live preview verified all 22 saved connections attach to dedicated output/input sockets. Inspected Furnace-Ports.png and corrected chevron orientation. Saved connection identities, filters and paid costs remain unchanged.

User save SHA256 before/after: 4BCD9BFA5BDD95DEED4E3E7FDE0A31E0F969D5401BD9462BB6F48AE306D6236B.

## Housing connection and bend correction

Added bronze necks and embedded seats between the authored socket discs and each machine housing. The original discs were carried by vertical supports without a horizontal housing connection. Neck lengths follow the authored workshop vessel, saddle and manifold geometry.

Routing now leaves sockets level, distributes height differences over the middle of the run, and uses circular elbows. Same-side layouts reject routes that fold back immediately against a socket. Horizontal clearance is checked against machine footprints so grading cannot lower a pipe into an endpoint housing.

Validation: all 4 port/curve Edit Mode tests and all 22 factory Play Mode tests passed. All 22 saved connections inspected; maximum per-segment turn was 7.6 degrees. Furnace-Connected.png and Crusher-Connected.png show the corrected housing attachments and smooth runs.

Save baseline for this correction: EA8140E0E4051A15CFF881AE417EC90CAD932747038D93D7911AE1B522165DD8.
