-- A new price version may be autosaved without a reason; it cannot leave Draft until the reason is given.
ALTER TABLE qtkd.price_list ADD CONSTRAINT price_list_revision_reason
  CHECK (parent_price_list_id IS NULL OR status IN ('Draft', 'Cancelled') OR adjustment_reason IS NOT NULL);
