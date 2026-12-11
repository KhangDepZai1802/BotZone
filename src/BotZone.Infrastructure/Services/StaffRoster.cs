namespace BotZone.Infrastructure.Services;

/// <summary>
/// What the owner reads about each staff account (D96, read only, owner only as before). Besides the code, role, state,
/// name and e-mail: the sessions still open (not ended, not expired) by client, with when each started; the last
/// sign-in; and the last 12 role changes made with <c>update_staff</c>, from the audit trail: when, by whom, why, the
/// role, state and code before, the role and state after, and how many sessions that change ended.
/// <c>update_staff</c> ends the sessions in the same transaction that writes its audit row, so both carry the same
/// <c>now()</c>: the sessions it ended are exactly those of the account whose <c>revoked_at</c> equals the change's
/// <c>occurred_at</c>. It also marks sessions that had already expired; only those still valid at that moment count.
/// </summary>
public static class StaffRoster
{
    public const string Query = """
        WITH changes AS (
            SELECT e.occurred_at, e.actor_user_id, e.reason, e.before_data, e.after_data,
                   COALESCE(e.after_data->>'userId', e.before_data->>'user_id') AS user_id
            FROM audit_events e
            WHERE e.action = 'update_staff' AND e.entity_type = 'command'
        )
        SELECT s.user_id id, s.staff_code, s.role, s.active, u.name, u.email,
               (SELECT count(*)::int FROM auth_sessions a WHERE a.user_id = s.user_id AND a.revoked_at IS NULL AND a.expires_at > now() AND a.client_type = 'winforms') live_winforms,
               (SELECT count(*)::int FROM auth_sessions a WHERE a.user_id = s.user_id AND a.revoked_at IS NULL AND a.expires_at > now() AND a.client_type = 'web') live_web,
               COALESCE((SELECT jsonb_agg(jsonb_build_object('client', l.client_type, 'started_at', l.created_at, 'expires_at', l.expires_at) ORDER BY l.created_at DESC)
                         FROM (SELECT a.client_type, a.created_at, a.expires_at FROM auth_sessions a
                               WHERE a.user_id = s.user_id AND a.revoked_at IS NULL AND a.expires_at > now()
                               ORDER BY a.created_at DESC LIMIT 20) l), '[]'::jsonb) live_sessions,
               (SELECT a.created_at FROM auth_sessions a WHERE a.user_id = s.user_id ORDER BY a.created_at DESC LIMIT 1) last_sign_in_at,
               (SELECT a.client_type FROM auth_sessions a WHERE a.user_id = s.user_id ORDER BY a.created_at DESC LIMIT 1) last_sign_in_client,
               (SELECT count(*)::int FROM changes c WHERE c.user_id = s.user_id) change_count,
               COALESCE((SELECT jsonb_agg(to_jsonb(h) ORDER BY h.occurred_at DESC)
                         FROM (SELECT c.occurred_at, c.actor_user_id by_id, COALESCE(x.name, c.actor_user_id, 'Hệ thống') by_name, COALESCE(c.reason, '') reason,
                                      c.before_data->>'staff_code' before_code, c.before_data->>'role' before_role, (c.before_data->>'active')::boolean before_active,
                                      c.after_data->>'role' after_role, (c.after_data->>'active')::boolean after_active,
                                      (SELECT count(*)::int FROM auth_sessions r WHERE r.user_id = s.user_id AND r.revoked_at = c.occurred_at AND r.expires_at > c.occurred_at) sessions_ended
                               FROM changes c LEFT JOIN "user" x ON x.id = c.actor_user_id
                               WHERE c.user_id = s.user_id
                               ORDER BY c.occurred_at DESC LIMIT 12) h), '[]'::jsonb) history
        FROM staff_profiles s JOIN "user" u ON u.id = s.user_id
        """;
}
