"""Verify actual Windows-rendered A4 PDFs contain the saved values."""
from pathlib import Path
import os
from pypdf import PdfReader
root=Path(os.environ["RUNNER_TEMP"])/"fixed-invoice-test"
files=list(root.rglob("*-mobile-A4.pdf"))
assert len(files)==2,files
for path in files:
    text="".join(p.extract_text() for p in PdfReader(path).pages)
    for digits in ("012345678901234","112345678901234","212345678901234"):
        assert digits in "".join(text.split()),(path,digits,text)
    for value in ("180","365"):
        assert value in text,(path,value)
    assert text.count("IMEI 1")==2 and text.count("IMEI 2")==1,(path,text)
    print("PASS printed handset identities",path.name)
