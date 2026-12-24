-- Why: row-level security of the tables this package owns, with the predicates ConfigurationDb states for them (FDW-6919).
CREATE SECURITY POLICY security.NotifyWebhookPolicy
    ADD FILTER PREDICATE security.fn_TenantFilter(TenantId, VisibilityGroupId) ON notify.WebhookNotificationConfiguration,
    ADD BLOCK PREDICATE security.fn_TenantWriteFilter(TenantId, VisibilityGroupId) ON notify.WebhookNotificationConfiguration AFTER INSERT,
    ADD BLOCK PREDICATE security.fn_TenantWriteFilter(TenantId, VisibilityGroupId) ON notify.WebhookNotificationConfiguration AFTER UPDATE,
    ADD BLOCK PREDICATE security.fn_TenantWriteFilter(TenantId, VisibilityGroupId) ON notify.WebhookNotificationConfiguration BEFORE UPDATE,
    ADD BLOCK PREDICATE security.fn_TenantWriteFilter(TenantId, VisibilityGroupId) ON notify.WebhookNotificationConfiguration BEFORE DELETE
    WITH (STATE = ON);
GO
