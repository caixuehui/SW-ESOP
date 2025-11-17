Place local copies of PDF.js here to enable offline fallback.

Expected filenames:
- pdf.min.js or pdf.js
- pdf.worker.min.js or pdf.worker.js

Recommended source (cdnjs):
- https://cdnjs.cloudflare.com/ajax/libs/pdf.js/3.11.174/pdf.min.js
- https://cdnjs.cloudflare.com/ajax/libs/pdf.js/3.11.174/pdf.worker.min.js

After loading, the code sets:
  pdfjsLib.GlobalWorkerOptions.workerSrc = '.../pdf.worker.min.js'
Adjust the path if you host the worker locally.
