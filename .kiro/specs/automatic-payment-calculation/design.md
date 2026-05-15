# Design Document: Automatic Payment Calculation

## Overview

This feature adds automatic payment calculation for hotel guests by combining accommodation costs with ordered services. The system will automatically generate payment records when services are ordered or when accommodation periods are completed. Payments will be visible in the client's payment history with detailed breakdowns showing accommodation and service components.

The feature addresses the current manual payment creation process by automating payment calculation based on:
1. **Accommodation costs**: Calculated from room price and stay duration
2. **Service costs**: Sum of all services ordered during the stay
3. **Automatic payment generation**: When services are ordered or stay is completed
4. **Payment breakdown**: Detailed view showing accommodation vs service costs

## Architecture

The automatic payment calculation system integrates with existing booking and service ordering workflows. It adds a new payment calculation service that listens to booking and service events.

```mermaid
graph TD
    A[Guest Books Room] --> B[Booking Created]
    C[Guest Orders Service] --> D[Service Order Created]
    
    B --> E[Payment Calculation Service]
    D --> E
    
    E --> F[Calculate Total Payment]
    F --> G[Generate Payment Record]
    G --> H[Store in Payments Table]
    H --> I[Display in Client Payments]
    
    I --> J[Guest Views Payments]
    I --> K[Staff Views Payments]
    
    subgraph "Existing Components"
        B
        D
    end
    
    subgraph "New Components"
        E
        F
        G
    end
```

## Sequence Diagrams

### Main Payment Calculation Flow

```mermaid
sequenceDiagram
    participant G as Guest
    participant FE as Frontend
    participant BC as Booking Controller
    participant SC as Services Controller
    participant PC as Payment Calculation Service
    participant DB as Database
    
    G->>FE: Book Room / Order Service
    FE->>BC/SC: Create Booking/Service Order
    BC/SC->>DB: Save Booking/Service Order
    
    BC/SC->>PC: Trigger Payment Calculation
    PC->>DB: Get Booking Details
    PC->>DB: Get Service Orders for Booking
    PC->>PC: Calculate Total (Accommodation + Services)
    PC->>DB: Create Payment Record
    DB-->>PC: Payment ID
    
    PC-->>BC/SC: Payment Created Successfully
    BC/SC-->>FE: Success Response
    FE-->>G: Confirmation with Payment Details
```

### Payment View Flow

```mermaid
sequenceDiagram
    participant U as User (Guest/Staff)
    participant FE as Frontend
    participant PC as Payments Controller
    participant DB as Database
    
    U->>FE: View Payments
    FE->>PC: Get Payments Request
    PC->>DB: Query Payments with Breakdown
    DB-->>PC: Payment Data with Details
    PC->>PC: Format Payment Breakdown
    PC-->>FE: Formatted Payments
    FE-->>U: Display Payments with Breakdown
```

## Components and Interfaces

### Component 1: Payment Calculation Service

**Purpose**: Calculates total payment amounts by combining accommodation costs with service orders and generates payment records.

**Interface**:
```csharp
public interface IPaymentCalculationService
{
    /// <summary>
    /// Calculate total payment for a booking including accommodation and services
    /// </summary>
    /// <param name="bookingId">Booking ID</param>
    /// <returns>Payment calculation result with breakdown</returns>
    Task<PaymentCalculationResult> CalculatePaymentForBookingAsync(int bookingId);
    
    /// <summary>
    /// Generate payment record after service order
    /// </summary>
    /// <param name="serviceOrderId">Service order ID</param>
    /// <returns>Payment ID if created, null if no payment needed</returns>
    Task<int?> GeneratePaymentForServiceOrderAsync(int serviceOrderId);
    
    /// <summary>
    /// Generate final payment when booking is completed
    /// </summary>
    /// <param name="bookingId">Booking ID</param>
    /// <returns>Payment ID</returns>
    Task<int> GenerateFinalPaymentForBookingAsync(int bookingId);
    
    /// <summary>
    /// Get payment breakdown for display
    /// </summary>
    /// <param name="paymentId">Payment ID</param>
    /// <returns>Detailed payment breakdown</returns>
    Task<PaymentBreakdown> GetPaymentBreakdownAsync(int paymentId);
}
```

**Responsibilities**:
- Calculate accommodation costs based on room price and stay duration
- Aggregate service order costs for a booking
- Generate payment records with proper breakdown
- Handle payment type assignment (accommodation, service, combined)
- Ensure idempotent payment generation

### Component 2: Enhanced Payments Controller

**Purpose**: Extends existing payments controller to support automatic payment display with breakdowns.

**Interface**:
```csharp
public class EnhancedPaymentsController : PaymentsController
{
    /// <summary>
    /// Get payments with detailed breakdown
    /// </summary>
    public Task<IActionResult> GetPaymentsWithBreakdown(int? guestId = null);
    
    /// <summary>
    /// Get payment details including accommodation and service items
    /// </summary>
    public Task<IActionResult> GetPaymentDetails(int paymentId);
}
```

**Responsibilities**:
- Display payments with accommodation/service breakdown
- Provide detailed payment views
- Maintain backward compatibility with existing payment views

### Component 3: Payment Event Handlers

**Purpose**: Listens to booking and service events to trigger automatic payment calculations.

**Interface**:
```csharp
public interface IPaymentEventHandler
{
    Task HandleBookingCreatedAsync(int bookingId);
    Task HandleServiceOrderCreatedAsync(int serviceOrderId);
    Task HandleBookingCompletedAsync(int bookingId);
    Task HandleBookingCancelledAsync(int bookingId);
}
```

**Responsibilities**:
- Subscribe to domain events
- Trigger payment calculations at appropriate times
- Handle edge cases (cancellations, modifications)

## Data Models

### Model 1: Payment Calculation Result

```csharp
public class PaymentCalculationResult
{
    public int BookingId { get; set; }
    public decimal AccommodationCost { get; set; }
    public decimal ServiceCost { get; set; }
    public decimal TotalCost { get; set; }
    public List<ServiceOrderItem> ServiceItems { get; set; } = new();
    public AccommodationDetails AccommodationDetails { get; set; } = new();
    public bool PaymentAlreadyExists { get; set; }
    public int? ExistingPaymentId { get; set; }
}

public class ServiceOrderItem
{
    public int ServiceOrderId { get; set; }
    public string ServiceName { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice { get; set; }
    public DateTime OrderDate { get; set; }
}

public class AccommodationDetails
{
    public int RoomId { get; set; }
    public string RoomCategory { get; set; } = "";
    public decimal DailyRate { get; set; }
    public DateTime CheckInDate { get; set; }
    public DateTime CheckOutDate { get; set; }
    public int Nights { get; set; }
    public decimal TotalAccommodationCost { get; set; }
}
```

**Validation Rules**:
- `TotalCost` must equal `AccommodationCost + ServiceCost`
- `Nights` must be positive integer
- All prices must be non-negative

### Model 2: Payment Breakdown

```csharp
public class PaymentBreakdown
{
    public int PaymentId { get; set; }
    public int BookingId { get; set; }
    public string GuestName { get; set; } = "";
    public DateTime PaymentDate { get; set; }
    public string PaymentType { get; set; } = "";
    public decimal TotalAmount { get; set; }
    
    // Breakdown
    public decimal AccommodationAmount { get; set; }
    public decimal ServicesAmount { get; set; }
    
    // Details
    public List<PaymentBreakdownItem> AccommodationItems { get; set; } = new();
    public List<PaymentBreakdownItem> ServiceItems { get; set; } = new();
}

public class PaymentBreakdownItem
{
    public string Description { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal TotalPrice { get; set; }
    public DateTime? ServiceDate { get; set; }
}
```

**Validation Rules**:
- `TotalAmount` must equal sum of all item total prices
- Each item must have non-negative quantity and prices

### Model 3: Enhanced Payment Database Model

```sql
-- New table for payment breakdown details
CREATE TABLE payment_details (
    id_payment_detail SERIAL PRIMARY KEY,
    id_plateg INTEGER NOT NULL REFERENCES plateg(id_plateg),
    item_type VARCHAR(20) NOT NULL CHECK (item_type IN ('accommodation', 'service')),
    description VARCHAR(255) NOT NULL,
    quantity INTEGER NOT NULL DEFAULT 1,
    unit_price DECIMAL(10,2) NOT NULL,
    total_price DECIMAL(10,2) NOT NULL,
    id_zakaz INTEGER NULL REFERENCES zakaz_yslug(id_zakaz),
    created_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP
);

-- New payment type for automatic payments
INSERT INTO type_plateg (nazvanie) VALUES ('Автоматический (проживание+услуги)');
```

## Algorithmic Pseudocode

### Main Payment Calculation Algorithm

```pascal
ALGORITHM CalculatePaymentForBooking
INPUT: bookingId of type integer
OUTPUT: PaymentCalculationResult

BEGIN
    ASSERT bookingId > 0
    
    // Step 1: Get booking details
    booking ← GetBookingFromDatabase(bookingId)
    ASSERT booking ≠ NULL
    
    // Step 2: Calculate accommodation cost
    nights ← CalculateNights(booking.DateIn, booking.DateOut)
    accommodationCost ← booking.Price * nights
    
    // Step 3: Get service orders for this booking
    serviceOrders ← GetServiceOrdersForBooking(bookingId)
    
    // Step 4: Calculate service cost
    serviceCost ← 0
    serviceItems ← EmptyList()
    
    FOR EACH order IN serviceOrders DO
        itemCost ← order.Quantity * order.UnitPrice
        serviceCost ← serviceCost + itemCost
        
        item ← CreateServiceOrderItem(order)
        serviceItems.Add(item)
    END FOR
    
    // Step 5: Check for existing payment
    existingPayment ← GetExistingPaymentForBooking(bookingId)
    
    // Step 6: Create result
    result ← New PaymentCalculationResult
    result.BookingId ← bookingId
    result.AccommodationCost ← accommodationCost
    result.ServiceCost ← serviceCost
    result.TotalCost ← accommodationCost + serviceCost
    result.ServiceItems ← serviceItems
    result.AccommodationDetails ← CreateAccommodationDetails(booking, nights)
    result.PaymentAlreadyExists ← (existingPayment ≠ NULL)
    result.ExistingPaymentId ← existingPayment?.Id
    
    RETURN result
END
```

**Preconditions**:
- bookingId must reference an existing booking
- Database connection must be available
- All required tables must exist

**Postconditions**:
- Returns valid PaymentCalculationResult
- All calculations are mathematically correct
- Service items list contains all orders for the booking
- Accommodation details accurately reflect booking information

**Loop Invariants**:
- serviceCost equals sum of all processed item costs
- serviceItems contains all processed orders

### Payment Generation Algorithm

```pascal
ALGORITHM GeneratePaymentRecord
INPUT: calculationResult of type PaymentCalculationResult
       paymentType of type string
       staffId of type integer (nullable)
OUTPUT: paymentId of type integer

BEGIN
    ASSERT calculationResult ≠ NULL
    ASSERT calculationResult.TotalCost ≥ 0
    
    // Check if payment already exists
    IF calculationResult.PaymentAlreadyExists THEN
        RETURN calculationResult.ExistingPaymentId
    END IF
    
    // Create main payment record
    paymentId ← CreatePaymentInDatabase(
        bookingId: calculationResult.BookingId,
        paymentType: paymentType,
        amount: calculationResult.TotalCost,
        staffId: staffId
    )
    
    // Create accommodation breakdown item
    IF calculationResult.AccommodationCost > 0 THEN
        CreatePaymentDetail(
            paymentId: paymentId,
            itemType: "accommodation",
            description: "Проживание: " + calculationResult.AccommodationDetails.RoomCategory,
            quantity: calculationResult.AccommodationDetails.Nights,
            unitPrice: calculationResult.AccommodationDetails.DailyRate,
            totalPrice: calculationResult.AccommodationCost
        )
    END IF
    
    // Create service breakdown items
    FOR EACH serviceItem IN calculationResult.ServiceItems DO
        CreatePaymentDetail(
            paymentId: paymentId,
            itemType: "service",
            description: serviceItem.ServiceName,
            quantity: serviceItem.Quantity,
            unitPrice: serviceItem.UnitPrice,
            totalPrice: serviceItem.TotalPrice,
            serviceOrderId: serviceItem.ServiceOrderId
        )
    END FOR
    
    RETURN paymentId
END
```

**Preconditions**:
- calculationResult must be valid and complete
- Database must be accessible
- User must have appropriate permissions

**Postconditions**:
- Payment record created in database
- Payment details created for all items
- Returns new payment ID
- Idempotent: returns existing payment ID if already exists

**Loop Invariants**:
- All processed service items have corresponding payment details
- Total payment amount equals sum of all created detail items

## Key Functions with Formal Specifications

### Function 1: CalculateNights()

```csharp
public int CalculateNights(DateTime checkIn, DateTime checkOut)
```

**Preconditions**:
- `checkIn` must be less than or equal to `checkOut`
- Both dates must be valid DateTime values
- Time component should be ignored for night calculation

**Postconditions**:
- Returns positive integer representing number of nights
- For same-day check-in/check-out, returns 1 (minimum charge)
- Calculation is inclusive of check-in day, exclusive of check-out day
- No side effects on input parameters

**Mathematical Specification**:
```
Let nights = (checkOut.Date - checkIn.Date).Days
If nights < 1 then return 1
Else return nights
```

### Function 2: GetServiceOrdersForBooking()

```csharp
public List<ServiceOrder> GetServiceOrdersForBooking(int bookingId)
```

**Preconditions**:
- `bookingId` must be greater than 0
- Database connection must be available
- User must have read permissions for service orders

**Postconditions**:
- Returns list of service orders for the specified booking
- List may be empty if no service orders exist
- All returned orders have `bookingId` matching input parameter
- No modifications to database state

**Loop Invariants**:
- Each iteration processes one database record
- All processed records belong to the specified booking

### Function 3: CreatePaymentDetail()

```csharp
public void CreatePaymentDetail(int paymentId, string itemType, string description, 
                                int quantity, decimal unitPrice, decimal totalPrice, 
                                int? serviceOrderId = null)
```

**Preconditions**:
- `paymentId` must reference existing payment
- `itemType` must be either "accommodation" or "service"
- `description` must be non-null and non-empty
- `quantity` must be greater than 0
- `unitPrice` and `totalPrice` must be non-negative
- `totalPrice` must equal `quantity * unitPrice` (within tolerance)
- For service items, `serviceOrderId` must reference existing service order

**Postconditions**:
- Payment detail record created in database
- Record linked to specified payment
- All values stored as provided
- Database constraints satisfied

## Example Usage

```csharp
// Example 1: Automatic payment after service order
public async Task<IActionResult> OrderService(int serviceId, int bookingId, int quantity)
{
    // Existing service order logic
    var orderId = await _serviceRepository.CreateServiceOrderAsync(serviceId, bookingId, quantity);
    
    // New automatic payment generation
    var paymentId = await _paymentService.GeneratePaymentForServiceOrderAsync(orderId);
    
    if (paymentId.HasValue)
    {
        TempData["Success"] = $"Услуга заказана! Платёж #{paymentId} создан автоматически.";
    }
    else
    {
        TempData["Success"] = "Услуга заказана! Платёж будет создан при завершении проживания.";
    }
    
    return RedirectToAction("Index");
}

// Example 2: Final payment when booking completes
public async Task<IActionResult> CompleteBooking(int bookingId)
{
    // Update booking status
    await _bookingRepository.UpdateBookingStatusAsync(bookingId, "Завершено");
    
    // Generate final payment
    var paymentId = await _paymentService.GenerateFinalPaymentForBookingAsync(bookingId);
    
    TempData["Success"] = $"Бронирование завершено. Итоговый платёж #{paymentId} создан.";
    return RedirectToAction("Index");
}

// Example 3: View payments with breakdown
public async Task<IActionResult> MyPayments()
{
    var guestId = HttpContext.Session.GetInt32("guest_id");
    var payments = await _paymentService.GetPaymentsWithBreakdownAsync(guestId);
    
    return View(payments);
}
```

## Correctness Properties

### Property 1: Payment Amount Consistency
**For all** payments P in the system, **the sum** of all payment detail items must equal the total payment amount.
```
∀ P ∈ Payments: P.TotalAmount = Σ_{d∈P.Details} d.TotalPrice
```

### Property 2: No Duplicate Payments
**For each** booking B, **there exists at most one** automatic payment of type "Автоматический (проживание+услуги)".
```
∀ B ∈ Bookings: |{P ∈ Payments: P.BookingId = B.Id ∧ P.Type = "Автоматический"}| ≤ 1
```

### Property 3: Service Order Payment Linkage
**For each** service order S that has been paid, **there exists exactly one** payment detail item linking to that service order.
```
∀ S ∈ ServiceOrders where S.Paid = true: 
    ∃! D ∈ PaymentDetails: D.ServiceOrderId = S.Id ∧ D.ItemType = "service"
```

### Property 4: Non-Negative Amounts
**All** payment amounts and detail item prices must be non-negative.
```
∀ P ∈ Payments: P.TotalAmount ≥ 0
∀ D ∈ PaymentDetails: D.UnitPrice ≥ 0 ∧ D.TotalPrice ≥ 0 ∧ D.Quantity > 0
```

### Property 5: Idempotent Payment Generation
**For any** booking B and **any number** of payment generation attempts N, **the result** is always the same payment ID.
```
∀ B ∈ Bookings, ∀ N ∈ ℕ: GeneratePayment(B) = GeneratePayment(GeneratePayment(...GeneratePayment(B)...))
```

### Property 6: Accommodation Cost Calculation
**For any** booking B with daily rate R and nights N, **the accommodation cost** equals R × N.
```
∀ B ∈ Bookings: AccommodationCost(B) = B.DailyRate × CalculateNights(B.CheckIn, B.CheckOut)
```

### Property 7: Service Cost Aggregation  
**For any** booking B with service orders S₁, S₂, ..., Sₙ, **the total service cost** equals Σ(quantityᵢ × unitPriceᵢ).
```
∀ B ∈ Bookings: ServiceCost(B) = Σ_{i=1..n} (Sᵢ.Quantity × Sᵢ.UnitPrice)
```

### Property 8: Total Payment Calculation
**For any** booking B, **the total payment** equals accommodation cost plus service cost.
```
∀ B ∈ Bookings: TotalPayment(B) = AccommodationCost(B) + ServiceCost(B)
```

### Property 9: Night Calculation Consistency
**For any** dates D₁ ≤ D₂, **the number of nights** is at least 1 and equals (D₂.Date - D₁.Date).Days.
```
∀ D₁, D₂ where D₁ ≤ D₂: CalculateNights(D₁, D₂) = max(1, (D₂.Date - D₁.Date).Days)
```

### Property 10: Payment Timing
**When** a service order is created **and** the booking is active, **then** payment calculation is triggered.
```
∀ S ∈ ServiceOrders where IsActiveBooking(S.BookingId): PaymentCalculationTriggered(S)
```

### Property 11: Final Payment on Completion
**When** a booking status changes to "Завершено", **then** final payment is generated.
```
∀ B ∈ Bookings where B.Status = "Завершено": FinalPaymentGenerated(B)
```

### Property 12: Guest Payment Access Control
**For any** guest G and payment P, **G can view P** if and only if P belongs to G.
```
∀ G ∈ Guests, ∀ P ∈ Payments: CanView(G, P) ⇔ P.GuestId = G.Id
```

### Property 13: Staff Payment Access Control
**For any** staff member S with permissions, **S can view all** payments.
```
∀ S ∈ Staff where HasPermission(S, "view_all_payments"): ∀ P ∈ Payments: CanView(S, P)
```

### Property 14: Database Transaction Consistency
**During any** payment creation transaction, **the database state** remains consistent (no partial updates).
```
∀ T ∈ PaymentTransactions: During(T, DatabaseConsistent)
```

### Property 15: Concurrent Payment Creation Safety
**For any** concurrent payment creation attempts C₁, C₂ for the same booking, **the result** is consistent (no duplicates).
```
∀ C₁, C₂ ∈ ConcurrentPaymentCreations where C₁.BookingId = C₂.BookingId: Result(C₁) = Result(C₂) ∧ NoDuplicates
```

## Error Handling

### Error Scenario 1: Booking Not Found

**Condition**: When payment calculation is requested for non-existent booking ID
**Response**: Return validation error with message "Бронирование не найдено"
**Recovery**: Log error, return to caller with appropriate error response

### Error Scenario 2: Invalid Date Range

**Condition**: When check-out date is before check-in date
**Response**: Throw ArgumentException with message "Дата выезда должна быть после даты заезда"
**Recovery**: Validate dates before calculation, return validation error to user

### Error Scenario 3: Database Constraint Violation

**Condition**: When payment creation violates database constraints (duplicate, foreign key)
**Response**: Catch database exception, log details, return user-friendly error
**Recovery**: Implement retry logic for transient errors, validation for constraint errors

### Error Scenario 4: Payment Already Exists

**Condition**: When attempting to create duplicate automatic payment for booking
**Response**: Return existing payment ID (idempotent behavior)
**Recovery**: Check for existing payment before creation, return existing if found

## Testing Strategy

### Unit Testing Approach

**Test Cases**:
1. `CalculateNights` with various date ranges
2. `CalculatePaymentForBooking` with empty service orders
3. `CalculatePaymentForBooking` with multiple service orders
4. `GeneratePaymentRecord` idempotency test
5. `GetPaymentBreakdown` with mixed accommodation and service items

**Mocking Strategy**:
- Mock database layer for isolation
- Mock DateTime provider for consistent date testing
- Verify service interactions without actual database

### Property-Based Testing Approach

**Property Test Library**: FsCheck (for C#) or equivalent

**Properties to Test**:
1. **Commutativity**: Payment calculation should be independent of service order processing order
2. **Idempotence**: Calling payment generation twice should not create duplicate payments
3. **Associativity**: Total cost = accommodation cost + service cost (invariant)
4. **Non-negativity**: All calculated amounts must be non-negative

**Example Property Test**:
```csharp
[Property]
public Property PaymentTotalEqualsSumOfParts(int bookingId)
{
    return Prop.ForAll(
        Arb.From<int>().Filter(id => id > 0),
        bookingId =>
        {
            var result = CalculatePaymentForBooking(bookingId);
            return (result.AccommodationCost + result.ServiceCost)
                .Equals(result.TotalCost);
        });
}
```

### Integration Testing Approach

**Test Scenarios**:
1. End-to-end payment creation flow
2. Database constraint validation
3. Concurrent payment creation (race conditions)
4. Rollback scenarios on failure

**Test Data**:
- Create test bookings with various date ranges
- Create test service orders with different quantities
- Verify payment breakdown matches expected calculations

## Performance Considerations

### Calculation Optimization
- Cache room prices to avoid repeated database queries
- Batch service order queries for multiple bookings
- Implement lazy loading for payment details

### Database Optimization
- Add indexes on `payment_details(id_plateg)` for join performance
- Add composite index on `zakaz_yslug(id_progivanie, statys_zakaz)` for service queries
- Consider materialized views for frequently accessed payment summaries

### Scalability Considerations
- Payment calculation service should be stateless for horizontal scaling
- Implement circuit breaker pattern for database dependency
- Consider async processing for payment generation to avoid blocking UI

## Security Considerations

### Authorization
- Guests can only view their own payments
- Staff can view all payments but need appropriate permissions
- Payment creation requires staff permissions or automated system context

### Data Validation
- Validate all numeric inputs to prevent injection
- Sanitize description fields to prevent XSS
- Implement rate limiting on payment creation endpoints

### Audit Trail
- Log all automatic payment creations with timestamp and context
- Maintain history of payment modifications
- Implement reconciliation reports for financial auditing

## Dependencies

### Internal Dependencies
- Existing Booking system (`progivanie` table)
- Existing Service Order system (`zakaz_yslug` table)
- Existing Payment system (`plateg` table)
- Existing User authentication and session management

### External Dependencies
- PostgreSQL database with Npgsql connector
- ASP.NET Core framework
- Dependency injection container

### New Dependencies
- Payment calculation service (new component)
- Enhanced payments controller (extends existing)
- Payment details database table (new schema)