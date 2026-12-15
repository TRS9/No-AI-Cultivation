# Spirit Pipe routing modes

Spirit Pipes can be laid as a one-way chain. A run can end on open ground; selecting that open end as the next source continues the same delivery path, and the final run can terminate at a machine. No chest is needed as a relay.

While the Spirit Pipe tool is active, press **R** to cycle the preview:

1. **Rounded bends** — obstacle-aware route with softened corners (the existing default).
2. **Direct** — a straight run between the two sockets.
3. **90° bends** — an axis-aligned route with one right-angle turn.
4. **Curved** — a smooth cubic centerline between the sockets.

The current mode appears in the placement feedback strip. It is serialized per pipe, so save/load restores the chosen shape. Existing saves without a mode field remain rounded.

The icon baker rebuilt the complete catalogue: all 49 `ItemData` assets have sprites in `Assets/_Project/Sprites/Items/` and non-null `ItemData.icon` references.
