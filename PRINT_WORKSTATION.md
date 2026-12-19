# Workstation printing (Spare Parts)

1. Install and test the physical A4 / thermal / label printer on each workstation using its supported driver.
2. Set printer profile, device-name hint, copies (1–10), terminal defaults and branch invoice terms/warranty. Choose portrait/landscape A4 or thermal 58/80mm.
3. Auto prepare + no ask opens the authorized invoice PDF after successful posting. Ask before print stays on the invoice. The PDF contains collated copies; print one set, 100% scale. Barcode copies are separate label pages.
4. Browser print dialog controls the actual device. A remote web server cannot select or silently print to a client's USB device. No local executable or unrestricted command endpoint is installed. A silent print bridge requires an approved local client and device acceptance.
5. Retry from the original invoice if the printer fails. PDF audit records preparation, not physical success. Verify actual paper and printer queue.
6. Acceptance: compare invoice number, three-decimal totals, all four layouts, both languages, configured copies, scanner readability, retry and unchanged stock/payment/invoice counts. No dummy financial transactions in the operational database.

KWD accounting remains fixed to three decimals; KD/KWD display label and digit grouping do not convert currency.
