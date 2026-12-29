"""Where the private files lie. Pictures, models and results never belong into this repository."""
import os
from pathlib import Path
home=Path(__file__).parent.resolve()

def _find():
    if os.environ.get('DD3_LOCAL_ART'):return Path(os.environ['DD3_LOCAL_ART'])
    # Beside the checkout on the owner's PC, or the folder the tool grew up in
    for p in (home.parent,home.parents[2]/'local-art'):
        if (p/'SwinePrince-Pilot').is_dir():return p
    return home.parents[2]/'local-art'

ART=_find()
OUTPUT=ART/'DD3-Studio/output'
