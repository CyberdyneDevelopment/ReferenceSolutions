#!/usr/bin/env bash
# tests/10-pipelines.sh — Pipeline endpoint tests
# A pipeline is a graph. The routes that created, updated, read the status of and ran a stage-list pipeline are gone (FDW-1591);
# what answers is the list, the delete and the graph routes.

test_pipelines() {
    describe "Pipelines"

    # ── Auth Matrix ──
    it "GET /pipelines without auth returns 401"
    anon_get "/pipelines"
    assert_status 401

    it "GET /pipelines as viewer returns 200"
    viewer_get "/pipelines"
    assert_status 200

    it "DELETE /pipelines/NoSuchPipeline as operator returns 403"
    operator_delete "/pipelines/NoSuchPipeline"
    assert_status 403

    # ── List Pipelines ──
    it "GET /pipelines as admin returns array"
    admin_get "/pipelines"
    assert_status 200

    it "Pipelines is array"
    assert_json_array "."

    # ── 404 ──
    it "GET /pipelines/NonExistent/graph returns 404"
    admin_get "/pipelines/NonExistent/graph"
    assert_status 404
}
