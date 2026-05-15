# Implementation Plan

- [-] 1. Write bug condition exploration test
  - **Property 1: Bug Condition** - Room Availability Date Overlap Bug
  - **CRITICAL**: This test MUST FAIL on unfixed code - failure confirms the bug exists
  - **DO NOT attempt to fix the test or the code when it fails**
  - **NOTE**: This test encodes the expected behavior - it will validate the fix when it passes after implementation
  - **GOAL**: Surface counterexamples that demonstrate the bug exists
  - **Scoped PBT Approach**: For deterministic bugs, scope the property to concrete failing cases to ensure reproducibility
  - Test implementation details from Bug Condition in design: `isBugCondition(roomId, checkInDate, checkOutDate)` where system checks only room status without date overlap validation
  - The test assertions should match the Expected Behavior Properties from design: system should correctly check room availability considering date overlaps
  - Run test on UNFIXED code
  - **EXPECTED OUTCOME**: Test FAILS (this is correct - it proves the bug exists)
  - Document counterexamples found to understand root cause:
    - Room marked "Занят" but actually free on requested dates
    - Room marked "Свободен" but already booked on overlapping dates
    - Race conditions with simultaneous bookings
  - Mark task complete when test is written, run, and failure is documented
  - _Requirements: 1.1, 1.2, 1.3, 1.4_

- [~] 2. Write preservation property tests (BEFORE implementing fix)
  - **Property 2: Preservation** - Non-Buggy Room Status Display and Operations
  - **IMPORTANT**: Follow observation-first methodology
  - Observe behavior on UNFIXED code for non-buggy inputs:
    - Display of room statuses in admin and user interfaces
    - Administrative booking creation process
    - Room status updates when bookings are cancelled or completed
    - Availability checking without specific dates (status-only checks)
  - Write property-based tests capturing observed behavior patterns from Preservation Requirements
  - Property-based testing generates many test cases for stronger guarantees
  - Run tests on UNFIXED code
  - **EXPECTED OUTCOME**: Tests PASS (this confirms baseline behavior to preserve)
  - Mark task complete when tests are written, run, and passing on unfixed code
  - _Requirements: 3.1, 3.2, 3.3, 3.4_

- [ ] 3. Fix for room availability checking bug

  - [~] 3.1 Implement the fix
    - Modify `GetFreeRooms()` method in `BookingsController.cs` to accept date parameters and check date overlaps
    - Add new `CheckRoomAvailability()` method for transactional availability checking
    - Update `Create()` method to use transactional checking before creating bookings
    - Fix `UpdateStatus()` method to check for other active bookings before updating room status
    - Add database indexes for performance optimization of date overlap queries
    - _Bug_Condition: isBugCondition(roomId, checkInDate, checkOutDate) from design_
    - _Expected_Behavior: expectedBehavior(result) from design - system correctly checks availability considering date overlaps_
    - _Preservation: Preservation Requirements from design - display of statuses, admin operations, cancellation process_
    - _Requirements: 2.1, 2.2, 2.3, 2.4, 3.1, 3.2, 3.3, 3.4_

  - [~] 3.2 Verify bug condition exploration test now passes
    - **Property 1: Expected Behavior** - Room Availability Date Overlap Fix
    - **IMPORTANT**: Re-run the SAME test from task 1 - do NOT write a new test
    - The test from task 1 encodes the expected behavior
    - When this test passes, it confirms the expected behavior is satisfied
    - Run bug condition exploration test from step 1
    - **EXPECTED OUTCOME**: Test PASSES (confirms bug is fixed)
    - _Requirements: Expected Behavior Properties from design_

  - [~] 3.3 Verify preservation tests still pass
    - **Property 2: Preservation** - Non-Buggy Room Status Display and Operations
    - **IMPORTANT**: Re-run the SAME tests from task 2 - do NOT write new tests
    - Run preservation property tests from step 2
    - **EXPECTED OUTCOME**: Tests PASS (confirms no regressions)
    - Confirm all tests still pass after fix (no regressions)

- [~] 4. Checkpoint - Ensure all tests pass
  - Ensure all tests pass, ask the user if questions arise.