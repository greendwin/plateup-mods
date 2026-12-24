# Release helper for the whole repo (needs Git Bash; see "Release" in README.md).
#
#   make release            build, test and publish every mod plus manifest.json (asks before publishing)
#   make release DRAFT=1    the same as a pre-release, which players do not get
#   make release-dry        build and test, write dist/release/, publish nothing
#   make release-test       test the manifest builder

.PHONY: release release-dry release-test

release-dry:
	bash tools/release.sh --dry-run

release:
	bash tools/release.sh $(if $(DRAFT),--draft)

release-test:
	bash tools/test-release.sh
