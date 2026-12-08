-- Newest-first searches by time window, alone or per actor.
CREATE INDEX audit_log_acted_at_idx ON qtkd.audit_log (acted_at);
CREATE INDEX audit_log_actor_id_acted_at_idx ON qtkd.audit_log (actor_id, acted_at);
DROP INDEX qtkd.audit_log_actor_id_idx;
