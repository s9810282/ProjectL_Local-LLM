# Enemy reinforcements around a designated boss

When a boss-defeat battle enables its reinforcement pool, bind the existing supply to the victory target's entity ID during preparation. At each due enemy turn, read the living target's current field footprint from character facts. Expand it by the authored range padding and apply the existing spawn-cell exclusions. Headquarters battles use their existing structure footprint.

Count living regular field enemies at enemy-turn entry. Exclude the designated boss and units in the Boss category. With a limit of four, three regular enemies and a boss leave room for one reinforcement. Preserve the existing batch size, interval, supply accounting and retry rules.

Preparation, spawn calculation and Buffer publication must agree on the source identity. Keep character position in the character store, use the existing reinforcement event, and keep activation in the stage asset. Verify preparation without a headquarters, spawning and saturation through real enemy turns, and the existing headquarters and disabled cases.
