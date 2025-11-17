Drop PDF files here to simulate remote source when Esop:Ftp:Protocol=LOCAL.

Path pattern (relative to this folder):
  /{device}/{docType}/{code}_v{version}.pdf

Examples:
  /SJ-001/SOP/ABC-100_v1.pdf
  /DPH-001/TECH_CARD/X9-800_v2.pdf

Notes:
- docType must be one of: SOP, TECH_CARD, MOULD_CARD, INSPECT
- version is an integer
- device is used to route realtime queue updates to SignalR group device:{device}
