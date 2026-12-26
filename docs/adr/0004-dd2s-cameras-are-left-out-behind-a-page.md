# DD2's cameras are left out while one of our pages covers the window

DD2 keeps drawing its own world in full behind the mod: its menu's valley behind the Hamlet, the host run's road behind the
dungeon. Switching its cameras off, hiding their layers or unloading its scenes broke DD2 at the next change of mode, because it sets
its one lasting camera up again for each mode and expects to find it as it left it.

So nothing of DD2's is changed. While a page covers the window its cameras are taken out of the list the render pipeline is given
for that frame (`HiddenWorld`), and they are drawn again from the moment DD2 turns to a fight. A page that does not cover the window
must say so, or DD2 is missing behind it.
