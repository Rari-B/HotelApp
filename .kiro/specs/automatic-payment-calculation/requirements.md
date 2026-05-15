# Requirements Document: Automatic Payment Calculation

## Introduction

The Automatic Payment Calculation feature automates the creation of payment records for hotel guests by combining accommodation costs with ordered services. This eliminates manual payment entry and provides guests with transparent, detailed payment breakdowns.

## Requirements

### Requirement 1: Automated Payment Calculation
**User Story:** As a hotel guest, I want my payments to be automatically calculated when I order services or complete my stay, so that I don't have to manually request billing.

**Acceptance Criteria:**
1. Payment is automatically calculated when a guest orders a service
2. Final payment is automatically generated when a booking is completed  
3. Payment amounts correctly combine accommodation and service costs
4. No duplicate payments are created for the same booking

### Requirement 2: Payment Breakdown Display
**User Story:** As a hotel guest, I want to see a detailed breakdown of my payments showing accommodation vs service charges, so that I understand what I'm paying for.

**Acceptance Criteria:**
1. Payment list shows total amount with accommodation/service subtotals
2. Payment details view shows individual service items with quantities and prices
3. Accommodation details show room category, nightly rate, and stay duration
4. Breakdown is visible to both guests (their own) and staff (all)

### Requirement 3: Integration with Existing Systems
**User Story:** As a system administrator, I want the payment calculation feature to integrate seamlessly with existing booking and service systems, so that we don't disrupt current operations.

**Acceptance Criteria:**
1. Works with existing booking creation and completion workflows
2. Integrates with existing service ordering process
3. Maintains backward compatibility with existing payment views
4. Uses existing authentication and authorization mechanisms
5. **Clarification:** Allow partial integration - system works when just booking workflows are integrated

### Requirement 4: Payment Calculation Service
**User Story:** As a developer, I need a payment calculation service that can accurately combine accommodation and service costs, so that payments are calculated correctly.

**Acceptance Criteria:**
1. Calculate accommodation cost based on room price and stay duration
2. Aggregate service order costs for a booking
3. Calculate total payment amount (accommodation + services)
4. Generate payment records idempotently (no duplicates)

### Requirement 5: Payment Event Handling
**User Story:** As a system, I need to automatically trigger payment calculations when relevant events occur, so that payments are created at the right time.

**Acceptance Criteria:**
1. Handle service order creation events
2. Handle booking completion events
3. Handle booking cancellation events
4. Ensure proper timing of payment generation

### Requirement 6: Enhanced Payment Display
**User Story:** As a user, I want to see enhanced payment views with detailed breakdowns, so that I can easily understand my charges.

**Acceptance Criteria:**
1. Payment list with breakdown (total, accommodation, services)
2. Payment details view with line items
3. Printable PDF receipts with detailed breakdown
4. Mobile-responsive payment views

### Requirement 7: Database Schema Updates
**User Story:** As a database administrator, I need updated database schemas to support payment breakdowns, so that detailed payment data can be stored.

**Acceptance Criteria:**
1. Create payment_details table for breakdown items
2. Add new payment type for automatic payments
3. Update existing views to include breakdown data only when they are actually updated
4. Maintain data integrity with proper constraints

### Requirement 8: Performance Requirements
**User Story:** As a user, I want the payment system to be fast and responsive, so that I don't experience delays when viewing or creating payments.

**Acceptance Criteria:**
1. Payment calculation completes within 2 seconds
2. Payment list loads within 3 seconds with up to 1000 records
3. Database queries use appropriate indexes
4. Concurrent payment creation handles race conditions

### Requirement 9: Reliability Requirements
**User Story:** As a business owner, I need the payment system to be reliable and handle errors gracefully, so that we don't lose payment data or create incorrect charges.

**Acceptance Criteria:**
1. Payment calculation is idempotent (no duplicate payments)
2. Failed payment creation attempts are logged and retried (allow retries even when no attempt was made)
3. Database transactions ensure data consistency and prohibit any inconsistent state during active transactions
4. System recovers gracefully from database outages

### Requirement 10: Security Requirements
**User Story:** As a security officer, I need proper authorization and data protection for payment information, so that guest financial data remains secure.

**Acceptance Criteria:**
1. Guests can only view their own payments (enforced whenever an authenticated guest tries to access payments)
2. Staff require appropriate permissions to view all payments (deny access entirely when permissions are missing)
3. Payment creation requires authentication
4. All financial data is protected from unauthorized access

## Technical Constraints

### Technology Stack
- Backend: ASP.NET Core (C#)
- Database: PostgreSQL with Npgsql connector
- Frontend: Razor Pages with Bootstrap
- Testing: xUnit for unit tests, FsCheck for property-based tests

### Integration Points
- Must integrate with existing booking system (`progivanie` table)
- Must integrate with existing service ordering system (`zakaz_yslug` table)
- Must extend existing payment system (`plateg` table)
- Must use existing authentication and session management

### Deployment Constraints
- Zero-downtime deployment for database schema changes
- Backward compatibility with existing payment data
- Migration scripts for production database
- Rollback capability if issues arise

## Data Requirements

### Payment Calculation Data
- Booking information: room category, daily rate, check-in/check-out dates
- Service orders: service name, quantity, unit price, order date
- Guest information: name, contact details

### Payment Display Data
- Payment header: total amount, payment date, payment type
- Accommodation details: room category, nights, nightly rate, subtotal
- Service details: service name, quantity, unit price, subtotal, order date
- Guest information: for receipt generation

### Audit Data
- Payment creation timestamp and user/system context
- Modification history for payment records
- Error logs for failed payment calculations

## Interface Requirements

### User Interfaces
1. Enhanced payment list page with breakdown
2. Payment details page with line items
3. Service ordering confirmation with payment info
4. Printable PDF receipts

### API Interfaces
1. Payment calculation endpoint: `POST /api/payments/calculate/{bookingId}`
2. Payment generation endpoint: `POST /api/payments/generate`
3. Payment breakdown endpoint: `GET /api/payments/{paymentId}/breakdown`

### Database Interfaces
1. Payment details table schema
2. Updated payment queries with joins
3. New payment type record
4. Indexes for performance optimization

## Dependencies

### Internal Dependencies
- Existing booking management system
- Existing service ordering system
- Existing payment system
- Existing user authentication system
- Existing database infrastructure

### External Dependencies
- PostgreSQL database server
- ASP.NET Core runtime
- Web server (IIS, Kestrel, or other)
- PDF generation library (for receipts)

### Development Dependencies
- .NET SDK 6.0 or later
- PostgreSQL development environment
- Testing frameworks (xUnit, FsCheck)
- CI/CD pipeline for deployment

## Assumptions

1. Booking prices are stored as daily rates in the database
2. Service orders are linked to specific bookings via `id_progivanie`
3. Payment types are managed in the `type_plateg` table
4. User sessions properly identify guest vs staff users
5. Database transactions are available and reliable
6. The system has appropriate backup and recovery procedures

## Risks and Mitigations

### Data Consistency Risk
**Risk:** Payment details may become inconsistent with service orders
**Mitigation:** Use database transactions, implement reconciliation reports

### Performance Risk
**Risk:** Payment calculation may be slow for bookings with many services
**Mitigation:** Implement caching, optimize database queries, add indexes

### Integration Risk
**Risk:** Changes may break existing payment functionality
**Mitigation:** Thorough testing, backward compatibility, phased rollout

### Security Risk
**Risk:** Unauthorized access to payment breakdowns
**Mitigation:** Proper authorization checks, audit logging, penetration testing

## Success Metrics

### Usage Metrics
- Percentage of payments created automatically vs manually
- Number of payment breakdown views per day
- Average time spent viewing payment details

### Performance Metrics
- Average payment calculation time (target: <2 seconds)
- Payment list load time (target: <3 seconds)
- Database query performance for payment queries

### Quality Metrics
- Number of payment calculation errors per day
- Number of duplicate payments created
- User satisfaction with payment breakdown clarity

### Business Metrics
- Reduction in manual payment entry time
- Increase in guest satisfaction with billing transparency
- Reduction in billing disputes and inquiries