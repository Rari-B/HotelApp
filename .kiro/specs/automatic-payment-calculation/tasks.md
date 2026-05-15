# Tasks: Automatic Payment Calculation

## Phase 1: Database Schema Updates

### 1.1 Create payment_details table
- Create new table `payment_details` with columns:
  - `id_payment_detail` SERIAL PRIMARY KEY
  - `id_plateg` INTEGER NOT NULL REFERENCES plateg(id_plateg)
  - `item_type` VARCHAR(20) NOT NULL CHECK (item_type IN ('accommodation', 'service'))
  - `description` VARCHAR(255) NOT NULL
  - `quantity` INTEGER NOT NULL DEFAULT 1
  - `unit_price` DECIMAL(10,2) NOT NULL
  - `total_price` DECIMAL(10,2) NOT NULL
  - `id_zakaz` INTEGER NULL REFERENCES zakaz_yslug(id_zakaz)
  - `created_at` TIMESTAMP DEFAULT CURRENT_TIMESTAMP
- Add index on `id_plateg` for join performance
- Create foreign key constraint to `plateg` table
- Create foreign key constraint to `zakaz_yslug` table (nullable)

### 1.2 Add new payment type
- Insert new payment type into `type_plateg` table:
  - `nazvanie`: 'Автоматический (проживание+услуги)'
  - Ensure no duplicate payment type names
- Verify insertion with SELECT query

### 1.3 Update existing database views
- Review existing views that reference `plateg` table
- Update views to optionally include breakdown data when available
- Ensure backward compatibility for existing queries
- Test that existing functionality still works

## Phase 2: Core Payment Calculation Service

### 2.1 Create IPaymentCalculationService interface
- Define interface with methods:
  - `CalculatePaymentForBookingAsync(int bookingId)`
  - `GeneratePaymentForServiceOrderAsync(int serviceOrderId)`
  - `GenerateFinalPaymentForBookingAsync(int bookingId)`
  - `GetPaymentBreakdownAsync(int paymentId)`
- Include XML documentation for all methods
- Define data transfer objects (DTOs):
  - `PaymentCalculationResult`
  - `ServiceOrderItem`
  - `AccommodationDetails`
  - `PaymentBreakdown`
  - `PaymentBreakdownItem`

### 2.2 Implement PaymentCalculationService
- Create class `PaymentCalculationService : IPaymentCalculationService`
- Implement accommodation cost calculation:
  - Get booking details from database
  - Calculate nights: `(checkOut.Date - checkIn.Date).Days`
  - Handle same-day check-in/check-out (minimum 1 night)
  - Calculate total: `dailyRate * nights`
- Implement service cost aggregation:
  - Query `zakaz_yslug` table for booking
  - Sum `quantity * unit_price` for all services
  - Include only services with appropriate status
- Implement total calculation: `accommodation + services`
- Add error handling for invalid booking IDs

### 2.3 Implement payment generation logic
- Create `GeneratePaymentRecord` method
- Check for existing payments to ensure idempotence
- Create payment in `plateg` table with type 'Автоматический'
- Create payment detail records in `payment_details` table
  - One record for accommodation (if cost > 0)
  - One record per service order
- Use database transaction for data consistency
- Return payment ID or existing payment ID

### 2.4 Add unit tests for PaymentCalculationService
- Test `CalculateNights` with various date ranges
- Test payment calculation with empty service orders
- Test payment calculation with multiple service orders
- Test idempotent payment generation
- Test error handling for invalid inputs

## Phase 3: Payment Event Handlers

### 3.1 Create IPaymentEventHandler interface
- Define interface with methods:
  - `HandleBookingCreatedAsync(int bookingId)`
  - `HandleServiceOrderCreatedAsync(int serviceOrderId)`
  - `HandleBookingCompletedAsync(int bookingId)`
  - `HandleBookingCancelledAsync(int bookingId)`
- Define event data structures if needed

### 3.2 Implement PaymentEventHandler
- Create class `PaymentEventHandler : IPaymentEventHandler`
- Implement service order handling:
  - Get booking ID from service order
  - Check if booking is active
  - Call `GeneratePaymentForServiceOrderAsync`
  - Log result or errors
- Implement booking completion handling:
  - Verify booking status is 'Завершено'
  - Call `GenerateFinalPaymentForBookingAsync`
  - Ensure all services are included
- Implement booking cancellation handling:
  - Mark related payments as cancelled if appropriate
  - Respect cancellation policies
- Add logging for all event processing

### 3.3 Integrate with existing controllers
- Modify `ServicesController.OrderGuest` method:
  - Call payment event handler after service order creation
  - Update success message to include payment info
  - Handle cases where payment is deferred
- Modify `BookingsController.UpdateStatus` method:
  - Check if status is 'Завершено'
  - Trigger final payment generation
  - Update success message
- Ensure error handling doesn't break existing functionality

### 3.4 Add integration tests for event handling
- Test service order triggers payment
- Test booking completion triggers final payment
- Test idempotent event processing
- Test error recovery in event handlers

## Phase 4: Enhanced Payment Display

### 4.1 Create EnhancedPaymentsController
- Extend existing `PaymentsController`
- Add new action `GetPaymentsWithBreakdown`:
  - Accept optional `guestId` parameter
  - Query payments with join to `payment_details`
  - Format breakdown data for display
  - Apply authorization: guests see only their payments
- Add new action `GetPaymentDetails`:
  - Accept `paymentId` parameter
  - Return detailed breakdown with line items
  - Include accommodation and service details
  - Apply proper authorization checks

### 4.2 Update payment views
- Create new view `PaymentsWithBreakdown.cshtml`:
  - Display total, accommodation subtotal, services subtotal
  - Add filtering by date range and payment type
  - Add export to PDF option
  - Ensure mobile-responsive design
- Create new view `PaymentDetails.cshtml`:
  - Show accommodation line item with details
  - Show each service as separate line item
  - Display quantities, unit prices, and totals
  - Add "Print Receipt" button
  - Include navigation back to payment list
- Update existing payment views to link to new detailed views

### 4.3 Implement PDF receipt generation
- Create `ReceiptService` for PDF generation
- Include hotel logo and contact information
- Format payment breakdown clearly
- Include guest information and payment date
- Add watermark or security features if needed
- Test PDF generation with sample data

### 4.4 Add authorization checks
- Implement `[Authorize]` attributes appropriately
- Add custom authorization logic for guest payments
- Ensure staff permissions are checked
- Log unauthorized access attempts
- Test authorization with different user roles

## Phase 5: Performance Optimization

### 5.1 Add database indexes
- Add composite index on `zakaz_yslug(id_progivanie, statys_zakaz)`
- Add index on `payment_details(id_plateg, item_type)`
- Add index on `plateg(id_progivanie, id_type_plateg)`
- Analyze query performance with EXPLAIN
- Test index impact on query speed

### 5.2 Implement caching
- Cache room prices to avoid repeated database queries
- Cache payment calculations for recent bookings
- Implement cache invalidation on data changes
- Add configuration for cache duration
- Test cache hit rates and performance impact

### 5.3 Optimize payment queries
- Review all payment-related queries
- Use appropriate JOIN types and conditions
- Implement pagination for payment lists
- Add query timeout protection
- Test with large datasets (1000+ records)

### 5.4 Add performance monitoring
- Log payment calculation times
- Monitor database query performance
- Set up alerts for slow operations
- Create performance dashboard if needed
- Establish performance baselines

## Phase 6: Security Implementation

### 6.1 Implement payment access control
- Add authorization filter for payment endpoints
- Ensure guests can only access their own payments
- Implement role-based access for staff
- Add permission checks for payment creation
- Test with different user scenarios

### 6.2 Add input validation
- Validate all numeric inputs (booking IDs, amounts)
- Sanitize description fields to prevent XSS
- Implement rate limiting on payment creation
- Add CSRF protection for payment forms
- Test with malicious input data

### 6.3 Implement audit logging
- Log all automatic payment creations
- Record user/system context for each payment
- Maintain modification history for payments
- Create reconciliation reports
- Ensure log data is secure and tamper-resistant

### 6.4 Add security testing
- Perform penetration testing on payment endpoints
- Test SQL injection prevention
- Test authorization bypass attempts
- Verify data encryption in transit and at rest
- Document security findings and fixes

## Phase 7: Testing and Quality Assurance

### 7.1 Write property-based tests
- Use FsCheck for property-based testing in C#
- Test commutativity: payment calculation order independence
- Test idempotence: no duplicate payments
- Test associativity: total = accommodation + services
- Test non-negativity: all amounts ≥ 0
- Run property tests with various generated inputs

### 7.2 Create integration test suite
- Test end-to-end payment creation flow
- Test database constraint validation
- Test concurrent payment creation (race conditions)
- Test rollback scenarios on failure
- Test with real database (not mocks)

### 7.3 Perform user acceptance testing
- Test with hotel staff users
- Test with guest users
- Verify payment breakdown clarity
- Test PDF receipt generation and printing
- Collect feedback and make improvements

### 7.4 Load and performance testing
- Simulate concurrent payment calculations
- Test with large number of service orders
- Measure response times under load
- Identify and fix performance bottlenecks
- Establish performance SLAs

## Phase 8: Deployment and Documentation

### 8.1 Create database migration scripts
- Script for `payment_details` table creation
- Script for new payment type insertion
- Script for index creation
- Script for view updates
- Include rollback scripts for each change

### 8.2 Update application configuration
- Add PaymentCalculationService to DI container
- Configure cache settings if implemented
- Set up connection strings for different environments
- Configure logging for payment operations
- Update appsettings for each environment

### 8.3 Create deployment documentation
- Document database migration steps
- Document configuration changes
- Document rollback procedures
- Document monitoring setup
- Create deployment checklist

### 8.4 Create user documentation
- Document new payment features for staff
- Create user guide for payment breakdown views
- Document PDF receipt generation
- Create troubleshooting guide
- Update existing documentation references

## Phase 9: Monitoring and Maintenance

### 9.1 Set up monitoring alerts
- Alert for payment calculation errors
- Alert for duplicate payment detection
- Alert for slow payment operations
- Alert for authorization failures
- Configure alert thresholds and recipients

### 9.2 Create operational reports
- Daily automatic vs manual payment counts
- Payment calculation error rates
- User access patterns for payment views
- Performance metrics dashboard
- Reconciliation reports for finance team

### 9.3 Plan for future enhancements
- Document feature requests from users
- Plan for additional payment types
- Consider integration with external payment gateways
- Plan for multi-currency support
- Document technical debt and improvement areas

### 9.4 Establish maintenance procedures
- Regular performance review schedule
- Database index maintenance
- Cache cleanup procedures
- Log rotation and archiving
- Backup and recovery testing