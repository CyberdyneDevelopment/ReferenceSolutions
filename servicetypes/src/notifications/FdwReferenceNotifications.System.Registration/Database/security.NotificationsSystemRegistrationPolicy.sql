-- Why: row-level security of the tables this package owns, with the predicates ConfigurationDb states for them (FDW-6919).
CREATE SECURITY POLICY security.NotificationsSystemRegistrationPolicy
    ADD FILTER PREDICATE security.fn_TenantFilter(TenantId, VisibilityGroupId) ON notify.SystemNotificationConfiguration,
    ADD BLOCK PREDICATE security.fn_TenantWriteFilter(TenantId, VisibilityGroupId) ON notify.SystemNotificationConfiguration AFTER INSERT,
    ADD BLOCK PREDICATE security.fn_TenantWriteFilter(TenantId, VisibilityGroupId) ON notify.SystemNotificationConfiguration AFTER UPDATE,
    ADD BLOCK PREDICATE security.fn_TenantWriteFilter(TenantId, VisibilityGroupId) ON notify.SystemNotificationConfiguration BEFORE UPDATE,
    ADD BLOCK PREDICATE security.fn_TenantWriteFilter(TenantId, VisibilityGroupId) ON notify.SystemNotificationConfiguration BEFORE DELETE
    WITH (STATE = ON);
GO
