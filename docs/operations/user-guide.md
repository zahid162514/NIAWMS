# Pilot user guide

Use the real application's approved HTTPS address. Local development is `https://localhost:7243/Account/Login`; the separate port 7343 preview uses synthetic data that disappears on restart. Do not enter real personnel or stock into the preview.

## Sign-in and administration

Accounts are created by an administrator; there is no public registration. On first login, change the initial password, enroll an authenticator when required and store the one-use recovery codes privately. Use a personal password of at least 14 characters. Ask the administrator for a verified reset if recovery codes are lost.

Administrators manage departments, employees and accounts. Create active organization records before linking business accounts. Assign only the required roles. A system administrator has no automatic warehouse or approval powers; independent review still requires another person.

## Daily workflows

| Task / role | Steps and result |
|---|---|
| Catalog/assets / warehouse staff | Create categories, a warehouse and bins; create fixed-unit quantity or serialized items. Register each serialized asset with its unique tag, make/model, condition and storage location. Print/scan its label to verify the authenticated lookup. Catalog creation alone does not add stock. |
| Receive/issue stock / warehouse staff | Choose quantity item/bin, quantity and reference or recipient/reason. Review and post. Use the fixed catalog unit; EA accepts whole units. The saved movement confirms the balance; an unsaved preview does not. |
| Transfer/count / warehouse staff | Transfer between different bins in one warehouse. For a count, pause physical movements, capture a snapshot, record the actual observation including zero and submit for review. A stale snapshot must be cancelled and recounted. |
| Count/adjustment review / warehouse manager | Review another person's submission and reason. Approval posts the authorized stock change atomically; proposals do not change stock. Correct posted mistakes through a reasoned compensating operation, never history editing. |
| Equipment request / employee | Find the serialized asset, enter purpose and requested/due dates, save and explicitly submit. Track own requests and cancel before issue where allowed. Approval does not reserve the asset. |
| Request decision / department manager | Open the department approval queue, inspect the request and independently approve/reject with a reason. Another manager must decide your own request. |
| Handover / warehouse staff | Open an approved request when its start time is reached, match the physical tag and record observed condition. Confirm physical handover. Only one open custody can exist per asset. |
| Physical return / warehouse staff | Match the tag, choose the receiving bin, actual condition, inspection outcome and missing-component notes. Confirm physical receipt. A damaged return creates the service hold/fault with the return; existing holds are not automatically cleared. |
| Service / warehouse staff and manager | Report faults, add work notes and record inspections. The manager closes eligible tickets after a passed inspection and separately clears service only when all conditions are satisfied. A fault never erases custody. |
| Reports / authorized readers | Use the dashboard and scoped lists. Employees see own records; managers see allowed department records; auditors have read access. WarehouseManager/Auditor runs consistency checks after import/recovery. |

Dates shown in workflow screens use Dhaka time. A scanned label opens a lookup; it does not issue, return or mutate stock.

## Uncertain results and errors

If the browser loses a response, retain the operation key and submitted values and follow the recovery/retry link. Reusing that key retrieves an already committed result; changing its payload is rejected. Check the saved record before creating a fresh deliberate operation. Never double-post merely because the screen timed out.

For a stale edit, reload current details before retrying. For denied access, ask the administrator to review the account/employee/department link and assigned role; do not share another user's session. An unavailable report means the service/database needs attention, not that inventory is zero. Report the route, time and correlation ID to the named [support owner](support.md), excluding credentials and recovery material.
