-- Accounting staff bill from the applied prices without browsing price lists; the chief accountant keeps access.
DELETE FROM qtkd.role_permission WHERE role = 'Accountant' AND permission_code = 'prices.view';
