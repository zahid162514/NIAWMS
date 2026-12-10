# Nagorik Intelligent Asset & Warehouse Management System (NIAWMS)

## MVP Requirements, Architecture & Development Roadmap

**Version:** 1.1 --- MVP Revision\
**Date:** 13 November 2026\
**Organization:** Nagorik TV\
**Delivery approach:** Agile, incremental delivery\
**Architecture:** Modular monolith using Clean Architecture principles\
**Proposed MVP duration:** 13 weeks, subject to team capacity and
requirements validation\
**Status:** Proposal for discussion; organizational workflows and
requirements require confirmation.

------------------------------------------------------------------------

## 1. Executive Summary

The Nagorik Intelligent Asset & Warehouse Management System (NIAWMS) is
a proposed internal platform for managing reusable broadcast equipment,
IT assets, and quantity-based warehouse stock at Nagorik TV.

The MVP will establish a reliable source of information for:

-   Broadcast equipment such as cameras, lenses, microphones, tripods,
    and lighting equipment.
-   IT assets such as laptops, desktops, monitors, printers, routers,
    and network devices.
-   Consumable stock such as cables, adapters, batteries, and office
    supplies.
-   Equipment requests, approvals, issue, return, and employee custody.
-   Warehouse locations, stock receipts, transfers, adjustments, and
    physical counts.
-   Basic maintenance status, operational reports, and audit history.

The MVP is deliberately narrower than a full ERP or warehouse management
suite. It prioritizes accurate records, accountable equipment custody,
reliable stock movements, secure access, and usable workflows.

The proposed architecture is a modular monolith using Clean Architecture
principles, ASP.NET Core, C#, Entity Framework Core, and SQL Server.
Business rules will remain independent of the web interface, database
provider, and any AI provider.

AI capabilities are not a dependency for the first production pilot. The
architecture will leave a controlled integration boundary for later
AI-assisted search and document processing. Stock calculations,
approvals, and operational decisions will remain deterministic and
auditable.

**MVP success means that a pilot team can register broadcast and IT
assets, manage consumable stock, request and issue equipment, record
returns, track movements, and produce reliable reports with tested
security and recovery procedures.**

## 2. Review of the Previous Proposal and MVP Changes

The previous proposal established a sound foundation: modular monolith,
Clean Architecture, separate asset and stock concepts, QR-based
workflows, controlled transactions, auditability, and AI governance.
These should be retained.

The main issue was scope. The previous 16-week plan combined
procurement, maintenance, advanced reporting, AI search, OCR,
forecasting, and production hardening. This is ambitious for a small
team and makes the minimum operational release less clear.

  -----------------------------------------------------------------------
  Previous proposal area  MVP decision            Reason
  ----------------------- ----------------------- -----------------------
  Clean Architecture and  Keep                    Maintainable boundaries
  modular monolith                                without
                                                  distributed-system
                                                  overhead

  Broadcast and IT asset  Keep                    Essential to the agreed
  registration                                    scope

  Quantity-based          Keep                    Required for
  warehouse inventory                             consumables

  QR-based asset          Keep                    Useful for issue and
  identification                                  return workflows

  Equipment request,      Keep                    Establishes custody and
  approval, issue, and                            accountability
  return                                          

  Stock receipt, issue,   Keep                    Establishes reliable
  transfer, adjustment,                           stock accounting
  and count                                       

  Full purchase-order     Defer                   Basic receiving
  workflow                                        references are
                                                  sufficient initially

  Advanced maintenance    Reduce                  Start with fault
  and vendor servicing                            reporting and
                                                  maintenance status

  Forecasting             Defer                   Requires sufficient,
                                                  reliable historical
                                                  data

  AI assistant and        Defer                   Add after permissions
  invoice OCR                                     and operational records
                                                  are proven

  Multiple warehouses     Defer unless essential  Start with one pilot
                                                  warehouse and multiple
                                                  storage locations

  Production hardening    Keep                    Security, backups,
                                                  audit, and testing are
                                                  MVP requirements
  -----------------------------------------------------------------------

The earlier proposal correctly identifies important safeguards: one
active custodian per serialized asset, controlled stock transactions,
and no AI updates to authoritative inventory records. These remain core
design constraints.

## 3. Project Objectives

### 3.1 General Objective

To design, develop, test, and pilot a secure and maintainable system
that improves the traceability, availability, accountability, and
management of broadcast equipment, IT assets, and warehouse stock at
Nagorik TV.

### 3.2 Specific Objectives

1.  Centralize selected broadcast asset, IT asset, and consumable stock
    records.
2.  Identify individually tracked equipment using unique asset tags and
    QR codes.
3.  Track quantity-based inventory by storage location.
4.  Record stock receipts, issues, transfers, counts, and authorized
    adjustments.
5.  Provide controlled equipment request, approval, checkout, and return
    workflows.
6.  Maintain employee custody and equipment condition history.
7.  Record equipment faults and prevent unavailable equipment from being
    issued.
8.  Provide dashboards, overdue lists, low-stock alerts, and movement
    reports.
9.  Enforce role-based access and maintain an audit trail of critical
    actions.
10. Demonstrate backup restoration, transaction integrity, and
    operational readiness before pilot release.

## 4. MVP Scope

### 4.1 Included Inventory Categories

**A. Broadcast and production assets**

-   Cameras and camera bodies.
-   Lenses and camera accessories.
-   Tripods and stabilizers.
-   Wired and wireless microphones.
-   Lighting equipment.
-   Audio and video production devices.
-   Monitors, recorders, and selected studio equipment.
-   Reusable field-production kits, if required for the pilot.

**B. IT and technical assets**

-   Laptops and desktop computers.
-   Monitors and printers.
-   Routers, switches, and access points.
-   UPS devices and storage devices.
-   Other individually assigned IT equipment.

**C. Quantity-managed warehouse stock**

-   HDMI, Ethernet, power, and other cables.
-   Adapters and connectors.
-   Batteries and accessories.
-   Stationery and office supplies.
-   Other approved consumables.

### 4.2 Included MVP Modules

  -----------------------------------------------------------------------
  Module                              MVP capabilities
  ----------------------------------- -----------------------------------
  Identity and Organization           Login, managed accounts, roles,
                                      employees, departments

  Item Catalog                        Categories, item details, tracking
                                      type, search and filters

  Asset Management                    Serialized asset registration, QR
                                      labels, condition, status, location

  Warehouse Inventory                 Locations, receiving, issuing,
                                      transfers, adjustments and counts

  Equipment Operations                Requests, approvals, availability
                                      checks, checkout, return and
                                      custody

  Maintenance Lite                    Fault reporting, maintenance
                                      status, repair notes and inspection

  Dashboard and Reports               Asset register, assignments, stock
                                      balance, movements, overdue and
                                      low-stock views

  Administration and Audit            Basic configuration, permissions
                                      and critical activity history
  -----------------------------------------------------------------------

### 4.3 MVP Boundary and Assumptions

The first pilot is proposed for **one agreed warehouse or operational
site**, with multiple rooms, shelves, cabinets, or bins represented as
storage locations. The application should be designed to support more
warehouses later, but multi-warehouse deployment is not a release
requirement unless discovery confirms it is essential.

Both broadcast and IT assets are in scope. The pilot should use an
agreed representative subset of equipment and consumables rather than
importing every historical record before workflows are validated.

Employee, department, asset category, location, and initial inventory
data must be provided or verified by authorized organizational
personnel.

### 4.4 Explicitly Out of Scope for MVP

-   Full purchase requisition, tender, and multi-level procurement
    approval.
-   Accounting, depreciation, general ledger, and financial ERP
    functions.
-   Advanced vendor contracts and service-level management.
-   Predictive maintenance.
-   AI forecasting and autonomous reorder decisions.
-   AI natural-language inventory assistant.
-   Invoice OCR that automatically creates or posts transactions.
-   Autonomous purchasing, approval, stock adjustment, or asset
    disposal.
-   Native Android/iOS applications.
-   RFID gates or automated warehouse hardware.
-   Complex multi-company or multi-tenant operation.
-   HR, payroll, newsroom, broadcast scheduling, or ERP integrations
    unless separately approved.

These are candidates for later phases, not hidden MVP dependencies.

## 5. Users and Access Roles

Final role names and approval authority must be confirmed with Nagorik
TV. Access must be enforced by the server, not merely by hiding
interface controls.

  -----------------------------------------------------------------------
  Proposed role                       MVP responsibilities
  ----------------------------------- -----------------------------------
  System Administrator                Manage accounts, roles,
                                      permissions, and system
                                      configuration

  Warehouse Manager                   Oversee stock, approve permitted
                                      adjustments, review movements and
                                      reports

  Warehouse Operator                  Register items, receive stock,
                                      issue and return equipment,
                                      transfer stock

  Department Manager                  Review and approve departmental
                                      equipment requests

  Employee / Requester                Search permitted records, request
                                      equipment, view own requests and
                                      assignments

  Auditor / Management Viewer         Read-only access to authorized
                                      reports and audit information
  -----------------------------------------------------------------------

**MVP security rules:**

-   No public administrator registration.
-   Accounts are created or enabled by authorized administrators.
-   Access is denied by default.
-   Permissions are enforced on every protected application operation.
-   Employee data and reports are restricted to authorized scopes.
-   Role and permission changes are recorded.
-   Stronger authentication is required for privileged accounts where
    supported by the approved identity provider.

## 6. Functional Requirements

Priority definitions: **Must** = required for MVP; **Should** =
desirable if capacity permits; **Later** = post-MVP.

### 6.1 Identity and Organization

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  FR-01                   Users shall             Must
                          authenticate using an   
                          approved identity       
                          mechanism.              

  FR-02                   Administrators shall    Must
                          create, disable, and    
                          manage user accounts.   

  FR-03                   The system shall        Must
                          enforce role-based      
                          permissions on the      
                          server.                 

  FR-04                   The system shall        Must
                          maintain employee and   
                          department records      
                          required for custody    
                          and approvals.          

  FR-05                   The system shall record Must
                          security-relevant       
                          account and permission  
                          changes.                

  FR-06                   Company SSO or external Later
                          identity-provider       
                          integration shall be    
                          added only after access 
                          and requirements are    
                          confirmed.              
  -----------------------------------------------------------------------

### 6.2 Catalog and Serialized Assets

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  FR-07                   Authorized users shall  Must
                          create, view, update,   
                          search, and deactivate  
                          catalog items.          

  FR-08                   Each catalog item shall Must
                          have a unique internal  
                          code and category.      

  FR-09                   Each item shall be      Must
                          configured as           
                          serialized equipment or 
                          quantity-managed stock. 

  FR-10                   Each serialized asset   Must
                          shall have a unique     
                          asset tag.              

  FR-11                   Asset records shall     Must
                          support serial number,  
                          make, model, condition, 
                          status, location, and   
                          optional purchase       
                          details.                

  FR-12                   The system shall        Must
                          generate a QR label     
                          that resolves to the    
                          authorized asset        
                          record.                 

  FR-13                   Asset history shall     Must
                          remain accessible after 
                          deactivation.           

  FR-14                   Photographs and         Should
                          supporting documents    
                          should be supported.    
  -----------------------------------------------------------------------

### 6.3 Warehouse and Quantity-Based Stock

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  FR-15                   The system shall        Must
                          maintain the pilot      
                          warehouse and its       
                          storage locations.      

  FR-16                   Authorized users shall  Must
                          record stock receipts   
                          with date, item,        
                          quantity, location, and 
                          reference.              

  FR-17                   Authorized users shall  Must
                          issue quantity-managed  
                          stock to an employee or 
                          department.             

  FR-18                   Authorized users shall  Must
                          transfer stock between  
                          configured locations.   

  FR-19                   Stock adjustments shall Must
                          include a reason and    
                          authorized actor.       

  FR-20                   The system shall        Must
                          support physical stock  
                          counts and discrepancy  
                          review.                 

  FR-21                   The system shall        Must
                          prevent unauthorized    
                          negative stock          
                          balances.               

  FR-22                   Every posted stock      Must
                          change shall have a     
                          traceable movement      
                          record.                 

  FR-23                   The system shall show   Must
                          on-hand and available   
                          quantities.             

  FR-24                   Configurable low-stock  Should
                          thresholds and in-app   
                          alerts should be        
                          available.              
  -----------------------------------------------------------------------

### 6.4 Equipment Requests, Issue, and Return

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  FR-25                   Employees shall submit  Must
                          equipment requests with 
                          purpose and required    
                          dates.                  

  FR-26                   Authorized managers     Must
                          shall approve or reject 
                          requests.               

  FR-27                   The system shall check  Must
                          that requested          
                          serialized equipment is 
                          eligible and available  
                          before issue.           

  FR-28                   Warehouse staff shall   Must
                          record issuing          
                          operator, receiving     
                          employee, date,         
                          expected return date,   
                          and condition.          

  FR-29                   QR scanning shall       Must
                          identify an asset       
                          during issue and        
                          return.                 

  FR-30                   A serialized asset      Must
                          shall not have more     
                          than one active         
                          custodian.              

  FR-31                   Returns shall record    Must
                          condition and missing   
                          or damaged components   
                          where applicable.       

  FR-32                   Damaged or unavailable  Must
                          equipment shall be      
                          blocked from ordinary   
                          issue until cleared.    

  FR-33                   Employees and managers  Must
                          shall be able to view   
                          request and assignment  
                          status.                 

  FR-34                   Overdue equipment shall Must
                          be identifiable in a    
                          report or dashboard.    
  -----------------------------------------------------------------------

### 6.5 Maintenance Lite

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  FR-35                   Authorized users shall  Must
                          report an equipment     
                          fault or damage.        

  FR-36                   A fault report shall    Must
                          identify the asset,     
                          reporter, date,         
                          description, and        
                          status.                 

  FR-37                   Equipment marked under  Must
                          maintenance shall not   
                          be available for issue. 

  FR-38                   An authorized user      Must
                          shall record inspection 
                          outcome and             
                          return-to-service       
                          decision.               

  FR-39                   Vendor servicing,       Later
                          scheduled maintenance   
                          plans, and repair-cost  
                          analytics are deferred. 
  -----------------------------------------------------------------------

### 6.6 Dashboard, Reports, and Audit

  -----------------------------------------------------------------------
  ID                      Requirement             Priority
  ----------------------- ----------------------- -----------------------
  FR-40                   The dashboard shall     Must
                          show key asset, stock,  
                          request, and overdue    
                          summaries.              

  FR-41                   Authorized users shall  Must
                          view the asset register 
                          and employee            
                          assignments.            

  FR-42                   Authorized users shall  Must
                          view stock balances by  
                          item and location.      

  FR-43                   The system shall        Must
                          provide stock movement  
                          and asset history       
                          views.                  

  FR-44                   Reports shall respect   Must
                          the user's access       
                          permissions.            

  FR-45                   Critical actions shall  Must
                          record actor,           
                          timestamp, action,      
                          affected record, and    
                          reason where relevant.  

  FR-46                   CSV or Excel export     Should
                          should be available for 
                          approved reports.       

  FR-47                   Advanced analytics and  Later
                          customized PDF          
                          reporting are post-MVP  
                          enhancements.           
  -----------------------------------------------------------------------

## 7. Core Business Rules and Workflows

### 7.1 Two Different Inventory Tracking Models

The system must not treat every item as a simple product with a quantity
field.

**Serialized assets** are individually identifiable and have a
lifecycle. Examples include a camera, laptop, microphone, or network
switch.

**Quantity-managed stock** is tracked by item and storage location.
Examples include HDMI cables, batteries, and adapters.

The tracking method must be selected when the catalog item is created.
Changing it after transactions exist requires a controlled migration; it
must not silently reinterpret historical records.

### 7.2 Serialized Asset Lifecycle

Proposed statuses:

-   Available
-   Issued
-   Under Maintenance
-   Unavailable
-   Lost
-   Retired

A serialized asset can have only one active custodian. An asset under
maintenance, lost, retired, or otherwise unavailable cannot be issued. A
reservation status may be added if date-based booking is confirmed as an
MVP requirement.

**Workflow:**

`Register Asset → Generate QR → Request → Approve → Issue/Scan → Active Custody → Return/Scan → Inspect → Available or Maintenance`

### 7.3 Quantity-Based Stock Workflow

`Receive → Put Away → Available Stock → Issue or Transfer → Count → Reconcile`

Stock corrections must be represented by an adjustment movement with a
reason and authorization. Users must not directly overwrite a stock
balance.

### 7.4 Equipment Request Workflow

Proposed states:

`Draft → Submitted → Approved → Issued → Returned → Closed`

Alternative outcomes include `Rejected` and `Cancelled`. The system must
validate permitted transitions. Approval does not mean that an asset has
physically been issued.

### 7.5 Return and Fault Workflow

`Return Scanned → Condition Recorded → Inspection → Available`

or

`Return Scanned → Fault Recorded → Under Maintenance → Inspection → Available or Retired`

A return record is not complete until the physical return and required
inspection information have been recorded.

### 7.6 Essential Data Integrity Rules

1.  Stock movements are posted through controlled application
    operations.
2.  A posted movement is not silently edited or deleted; corrections use
    reversal or adjustment records.
3.  Stock movement and balance updates occur in one database
    transaction.
4.  Concurrent requests must not issue the same asset or consume the
    same available quantity twice.
5.  Duplicate receipt or issue submissions must be detected.
6.  One serialized asset cannot have two active custodians.
7.  Assets under maintenance cannot be issued.
8.  Important status changes retain actor and timestamp information.
9.  Reports must reconcile with transaction history and respect access
    permissions.

## 8. Proposed MVP Data Model

This is a conceptual entity list, not a final physical SQL schema. The
approved ER diagram will define relationships, keys, constraints,
indexes, and aggregate boundaries.

### 8.1 Identity and Organization

-   **User** --- authenticated account.
-   **Role** --- named access role.
-   **Permission** --- individual authorized operation.
-   **Employee** --- employee identity and organizational details.
-   **Department** --- department or operational unit.
-   **AuditEvent** --- security and business activity history.

### 8.2 Catalog and Assets

-   **ItemCategory** --- broadcast, IT, consumable, or other agreed
    classification.
-   **CatalogItem** --- common item definition, unit, tracking type, and
    description.
-   **AssetInstance** --- one individually tracked physical asset.
-   **AssetDocument** --- optional photograph, warranty, or supporting
    file.

### 8.3 Warehouse and Stock

-   **Warehouse** --- pilot warehouse.
-   **StorageLocation** --- room, shelf, cabinet, or bin.
-   **StockBalance** --- current quantity by item and location, updated
    transactionally from posted movements.
-   **StockMovement** --- receipt, issue, transfer, or adjustment
    record.
-   **StockMovementLine** --- item, quantity, and location details for
    multi-line movements.
-   **InventoryCount** --- physical count session.
-   **InventoryCountLine** --- counted quantity and variance.

### 8.4 Requests and Custody

-   **EquipmentRequest** --- employee request and purpose.
-   **RequestLine** --- requested equipment or quantity.
-   **ApprovalDecision** --- approver, decision, timestamp, and
    comments.
-   **Checkout** --- physical issue transaction.
-   **CheckoutLine** --- issued asset or quantity.
-   **AssetCustody** --- active and historical custodian relationship.
-   **ReturnRecord** --- return transaction and condition.
-   **Inspection** --- return inspection outcome.

### 8.5 Maintenance and Notifications

-   **MaintenanceTicket** --- fault report and status.
-   **ServiceAction** --- repair or inspection notes.
-   **Notification** --- in-app notification and read status.

Some concepts may be implemented as value objects, child records, or
junction tables rather than independent aggregate roots. The final
design should avoid unnecessary tables while preserving clear business
ownership.

## 9. Technical Architecture

### 9.1 Architectural Style

Use a **modular monolith with Clean Architecture principles**.

This separates domain rules, application use cases, persistence,
presentation, and external integrations while keeping deployment and
operations manageable for an initial internal system.

The domain must not depend on ASP.NET Core MVC, Entity Framework Core,
SQL Server, or an AI provider.

### 9.2 Architecture Layers

  -----------------------------------------------------------------------
  Layer                   Responsibilities        Dependency rule
  ----------------------- ----------------------- -----------------------
  Presentation            ASP.NET Core MVC/Razor  Depends on Application
                          views, request          
                          handling, input models, 
                          QR scanning UI          

  Application             Use cases, commands,    Depends on Domain
                          queries, validation,    
                          authorization,          
                          transaction             
                          coordination,           
                          interfaces              

  Domain                  Entities, value         No infrastructure
                          objects, invariants,    dependency
                          lifecycle rules, stock  
                          and custody policies    

  Infrastructure          EF Core, SQL Server,    Implements Application
                          identity adapters, file interfaces
                          storage, notifications  
                          and integrations        

  Background Processing   Overdue checks,         Invokes defined
                          low-stock alerts,       Application use cases
                          approved scheduled jobs 
  -----------------------------------------------------------------------

### 9.3 Suggested Solution Structure

``` text
NIAWMS.sln
│
├── src/
│   ├── NIAWMS.Web/
│   │   ├── Controllers/
│   │   ├── Views/
│   │   ├── ViewModels/
│   │   ├── Authorization/
│   │   └── wwwroot/
│   │
│   ├── NIAWMS.Application/
│   │   ├── Identity/
│   │   ├── Catalog/
│   │   ├── Assets/
│   │   ├── Inventory/
│   │   ├── EquipmentOperations/
│   │   ├── Maintenance/
│   │   ├── Reporting/
│   │   └── Abstractions/
│   │
│   ├── NIAWMS.Domain/
│   │   ├── Identity/
│   │   ├── Catalog/
│   │   ├── Assets/
│   │   ├── Inventory/
│   │   ├── EquipmentOperations/
│   │   ├── Maintenance/
│   │   └── Common/
│   │
│   └── NIAWMS.Infrastructure/
│       ├── Persistence/
│       ├── Identity/
│       ├── Files/
│       ├── Notifications/
│       └── Configuration/
│
├── tests/
│   ├── NIAWMS.Domain.Tests/
│   ├── NIAWMS.Application.Tests/
│   ├── NIAWMS.Integration.Tests/
│   └── NIAWMS.Web.Tests/
│
└── docs/
    ├── requirements/
    ├── architecture/
    ├── database/
    └── operations/
```

A separate worker deployment is not required initially. Scheduled jobs
can run through a hosted background service if the hosting environment
supports it. A separate worker process can be introduced if operational
needs justify it.

### 9.4 Module Boundaries

1.  **Identity and Organization** --- accounts, roles, employees,
    departments.
2.  **Catalog and Asset Management** --- item definitions, serialized
    assets, asset status and identity.
3.  **Warehouse Inventory** --- locations, stock ledger, receipts,
    transfers, counts and adjustments.
4.  **Equipment Operations** --- requests, approvals, checkout, return
    and custody.
5.  **Maintenance** --- fault reporting, maintenance status and
    inspection.
6.  **Reporting and Administration** --- authorized summaries, audit
    views and configuration.

Modules may share one database in the MVP, but should access one another
through defined application contracts. Avoid unrestricted cross-module
table access and duplicated business rules.

### 9.5 Practices to Avoid

-   Do not introduce microservices without a demonstrated operational
    need.
-   Do not add Kafka, Kubernetes, or distributed caching by default.
-   Do not create generic repository abstractions for every entity
    merely to add layers.
-   Do not place business rules inside MVC controllers or Razor views.
-   Do not allow controllers to update stock balances directly.
-   Do not let AI services execute unrestricted SQL or bypass
    permissions.
-   Do not use one generic CRUD service for asset custody, stock
    accounting, and approvals.

## 10. Technology Stack

  -----------------------------------------------------------------------
  Area                    Proposed technology     Purpose
  ----------------------- ----------------------- -----------------------
  Backend                 C# and ASP.NET Core on  Application and web
                          a supported LTS release platform

  Web interface           ASP.NET Core MVC, Razor Responsive internal
                          Views, Bootstrap        interface

  ORM                     Entity Framework Core   Data access and
                                                  migrations

  Database                Microsoft SQL Server    Transactional system of
                                                  record

  Authentication          ASP.NET Core Identity   Identity and access
                          or approved company SSO 

  Authorization           Role- and policy-based  Server-side access
                          authorization           control

  QR                      QR generation and       Asset identification
                          browser/device camera   
                          scanning                

  Testing                 xUnit or equivalent     Unit and integration
                          .NET test framework     testing

  Logging                 Structured application  Diagnostics and audit
                          logging                 support

  Deployment              Organization-approved   Repeatable release
                          hosting and CI/CD       

  Background jobs         Hosted background       Overdue and low-stock
                          service initially       checks
  -----------------------------------------------------------------------

The exact .NET version, hosting environment, identity provider, QR
library, and notification provider must be confirmed against
organizational IT standards.

## 11. Non-Functional Requirements

These are proposed MVP quality requirements. Performance and
availability targets must be verified under an agreed pilot workload.

  -------------------------------------------------------------------------
  ID                Requirement       MVP expectation     Priority
  ----------------- ----------------- ------------------- -----------------
  NFR-01            Security          Secure              Must
                                      authentication,     
                                      least privilege,    
                                      server-side         
                                      authorization, CSRF 
                                      protection, secure  
                                      cookies and HTTPS   

  NFR-02            Data Integrity    Atomic stock        Must
                                      posting, database   
                                      constraints,        
                                      duplicate           
                                      protection and      
                                      concurrency control 

  NFR-03            Auditability      Record actor, UTC   Must
                                      timestamp, action,  
                                      affected record and 
                                      reason where        
                                      relevant            

  NFR-04            Resilience        Automated database  Must
                                      backup, documented  
                                      restore procedure   
                                      and demonstrated    
                                      restoration         

  NFR-05            Maintainability   Clear module        Must
                                      boundaries,         
                                      automated tests,    
                                      reviewed migrations 
                                      and code review     

  NFR-06            Privacy           Minimize employee   Must
                                      and supplier data;  
                                      restrict access and 
                                      define retention    

  NFR-07            Performance       Proposed p95        Should
                                      response time of    
                                      two seconds or less 
                                      for common          
                                      search/list         
                                      operations at an    
                                      agreed test scale   

  NFR-08            Availability      Define service and  Should
                                      recovery targets    
                                      based on approved   
                                      hosting and support 
                                      coverage            

  NFR-09            Usability         Responsive desktop  Must
                                      and mobile-browser  
                                      workflows; clear    
                                      validation and      
                                      error messages      

  NFR-10            Accessibility     Keyboard-operable   Should
                                      controls and WCAG   
                                      2.2 AA as a design  
                                      target where        
                                      practical           
  -------------------------------------------------------------------------

## 12. MVP Development Roadmap

The proposed MVP roadmap is **13 weeks**. It assumes an adequately
staffed small team, access to stakeholders, timely decisions, and a
manageable pilot dataset. It is indicative, not a guarantee that the
system can be deployed in 13 weeks regardless of team capacity.

### Sprint 0: Discovery, Foundation & Architecture --- 2 Weeks

  ---------------------------------------------------------------------------
  Category          Deliverables          Priority          Dependencies
  ----------------- --------------------- ----------------- -----------------
  Requirements      Stakeholder           Critical          None
                    discussions, agreed                     
                    pilot workflows, MVP                    
                    scope and glossary                      

  Process Design    Asset versus stock    Critical          Requirements
                    rules, roles,                           
                    approval and                            
                    exception workflows                     

  Architecture      Module boundaries,    Critical          Scope
                    dependency rules,                       
                    architecture                            
                    decisions and                           
                    deployment view                         

  Database          Initial conceptual    Critical          Domain design
                    ERD, keys,                              
                    constraints and                         
                    migration strategy                      

  Security          Authentication        Critical          Architecture
                    approach, role matrix                   
                    and secure                              
                    configuration                           

  Testing           Test projects, CI     High              Domain design
                    build and basic                         
                    automated checks                        

  Operations        Development/staging   High              Architecture
                    setup, logging,                         
                    backup and deployment                   
                    approach                                
  ---------------------------------------------------------------------------

**Demo:** Approved MVP scope, initial ERD, working application skeleton,
authentication proof, and successful CI build.

**Exit criteria:** Stakeholders approve pilot workflows and roles; the
application builds; initial domain and architecture decisions are
documented.

### Sprint 1: Identity, Catalog & Asset Registration --- 2 Weeks

  -----------------------------------------------------------------------
  Epic              User stories /    Main entities     Acceptance
                    deliverables                        criteria
  ----------------- ----------------- ----------------- -----------------
  Identity          Login/logout,     User, Role,       No public admin
                    managed accounts  Permission        signup; protected
                    and role                            actions deny
                    assignment                          unauthorized
                                                        users

  Organization      Employee and      Employee,         Custody and
                    department        Department        requests
                    records                             reference valid
                                                        records

  Catalog           Create, edit,     ItemCategory,     Unique item code;
                    categorize,       CatalogItem       required fields
                    search and filter                   validated
                    items                               

  Asset Register    Register          AssetInstance     Unique asset tag;
                    broadcast and IT                    status and
                    assets                              location recorded

  QR                Generate and scan Asset identifier  QR opens the
                    asset QR labels                     correct
                                                        authorized asset
                                                        record
  -----------------------------------------------------------------------

**Demo:** Create a camera and laptop, assign categories and locations,
generate QR labels, scan them, and demonstrate role-restricted access.

**Exit criteria:** Authorized users can manage catalog items and
serialized assets; identifiers are unique; core role checks pass.

### Sprint 2: Warehouse Locations & Stock Control --- 2 Weeks

  -----------------------------------------------------------------------
  Epic              User stories /    Main entities     Acceptance
                    deliverables                        criteria
  ----------------- ----------------- ----------------- -----------------
  Locations         Configure pilot   Warehouse,        Stock is
                    warehouse, rooms, StorageLocation   associated with a
                    shelves and bins                    valid location

  Receiving         Record            StockMovement     Repeated
                    quantity-based                      submission cannot
                    receipts and                        post the same
                    references                          receipt twice

  Issue             Issue consumables StockMovement,    Insufficient
                    to employee or    StockBalance      quantity is
                    department                          rejected

  Transfers         Transfer stock    StockMovement,    Both sides post
                    between locations StockBalance      atomically

  Adjustment        Record authorized StockMovement,    No silent balance
                    corrections and   AuditEvent        overwrite
                    reasons                             

  Stock Count       Record physical   InventoryCount,   Adjustment links
                    count and         CountLine         to count and
                    variance                            actor
  -----------------------------------------------------------------------

**Demo:** Receive 100 HDMI cables, transfer 30 to another location,
issue 5, perform a physical count, and inspect movement history.

**Exit criteria:** Balances reconcile with movements; negative stock and
duplicate posting are prevented; transaction tests pass.

### Sprint 3: Equipment Requests, Checkout & Return --- 3 Weeks

  -------------------------------------------------------------------------
  Epic              User stories /    Main entities       Acceptance
                    deliverables                          criteria
  ----------------- ----------------- ------------------- -----------------
  Requests          Employees request EquipmentRequest,   Requester can
                    equipment with    RequestLine         view status
                    purpose and dates                     

  Approvals         Authorized        ApprovalDecision    Only authorized
                    manager approves                      roles can decide
                    or rejects                            

  Availability      Check asset       AssetInstance,      Unavailable or
                    status and        availability policy issued assets
                    existing custody                      cannot be issued

  Checkout          Scan asset and    Checkout,           One active
                    record employee,  AssetCustody        custodian per
                    operator, date                        asset
                    and due date                          

  Return            Record return     ReturnRecord,       Custody closes
                    date, condition   Inspection          only after valid
                    and missing                           return
                    components                            

  Overdue           Identify assets   Checkout,           Overdue list
                    past expected     Notification        matches open
                    return date                           checkout records
  -------------------------------------------------------------------------

**Demo:** An employee requests a camera kit; a manager approves it;
warehouse staff scan it out; the employee returns it; staff record a
damaged microphone and route it to maintenance.

**Exit criteria:** End-to-end request, approval, issue and return
workflows pass; concurrent duplicate checkout is rejected.

### Sprint 4: Maintenance Lite, Reports & Notifications --- 2 Weeks

  ---------------------------------------------------------------------------
  Epic              User stories /      Main entities       Acceptance
                    deliverables                            criteria
  ----------------- ------------------- ------------------- -----------------
  Fault Reporting   Record asset fault, MaintenanceTicket   Fault links to
                    damage and reporter                     correct asset

  Maintenance       Block issue while   AssetInstance,      Unavailable asset
  Status            asset is under      MaintenanceTicket   cannot be issued
                    maintenance                             

  Inspection        Record outcome and  ServiceAction,      Only authorized
                    return-to-service   Inspection          users restore
                    decision                                availability

  Dashboard         Show asset totals,  Reporting queries   Totals reconcile
                    assignments,                            with source
                    requests and stock                      records
                    summaries                               

  Reports           Asset register,     Reporting queries   Access
                    custody, stock                          restrictions
                    balance, movement                       apply
                    and overdue reports                     

  Alerts            In-app low-stock    Notification        Repeated checks
                    and overdue alerts                      do not create
                                                            uncontrolled
                                                            duplicates
  ---------------------------------------------------------------------------

**Demo:** Report a damaged camera, mark it unavailable, show it excluded
from issue, clear it after inspection, and display stock and overdue
reports.

**Exit criteria:** Basic maintenance controls and operational reports
are usable; dashboard figures reconcile with source records.

### Sprint 5: Production Hardening & Pilot --- 2 Weeks

  -----------------------------------------------------------------------
  Category          Deliverables      Priority          Acceptance
                                                        criteria
  ----------------- ----------------- ----------------- -----------------
  Security          Review roles,     Critical          No unresolved
                    validation,                         critical/high
                    sessions, uploads                   security findings
                    and protected                       
                    operations                          

  Integrity         Test concurrency, Critical          No double issue
                    transactions and                    or duplicate
                    duplicate                           stock posting in
                    submissions                         defined tests

  Testing           Unit,             Critical          Critical business
                    integration,                        rules have
                    authorization and                   passing tests
                    end-to-end tests                    

  Data Preparation  Import pilot      Critical          Imported sample
                    assets and stock;                   matches verified
                    map and reconcile                   source records
                    records                             

  Operations        Backup, restore,  Critical          Restore and
                    logging, health                     rollback are
                    checks and                          demonstrated
                    rollback runbook                    

  User Acceptance   Train pilot users Critical          Pilot workflows
                    and record UAT                      signed off by
                    results                             stakeholders
  -----------------------------------------------------------------------

**Demo:** Complete a full employee-to-warehouse workflow, show test
evidence, restore a backup, and review pilot acceptance results.

**Exit criteria:** All production release gates in Section 15 are met. A
failed critical gate blocks release.

## 13. Incremental Business Value

  -----------------------------------------------------------------------
  Milestone               Capability              Demonstrable value
  ----------------------- ----------------------- -----------------------
  After Sprint 1 --- Week Asset Catalog           Broadcast and IT assets
  4                                               can be registered,
                                                  identified and
                                                  permission-controlled

  After Sprint 2 --- Week Warehouse Control       Consumables can be
  6                                               received, issued,
                                                  transferred and
                                                  reconciled

  After Sprint 3 --- Week Equipment Operations    Requests, approvals,
  9                                               checkout, return and
                                                  custody are traceable

  After Sprint 4 --- Week Operational Visibility  Faults, stock alerts,
  11                                              overdue items and
                                                  essential reports are
                                                  available

  After Sprint 5 --- Week MVP Pilot Candidate     Security, testing,
  13                                              backup, migration and
                                                  user acceptance are
                                                  demonstrated
  -----------------------------------------------------------------------

A milestone is accepted based on working functionality and evidence, not
simply because its scheduled week has elapsed.

## 14. Testing Strategy

### 14.1 Unit Tests

Test domain rules independently of the database and web interface:

-   An issued asset cannot be issued again.
-   An asset under maintenance cannot be issued.
-   A retired or lost asset cannot become available through an ordinary
    return.
-   Available stock cannot become negative.
-   Invalid request-state transitions are rejected.
-   Unauthorized users cannot execute protected use cases.

### 14.2 Integration Tests

Test persistence and transactional behavior:

-   Receipt increases the correct location balance.
-   Transfer decreases the source and increases the destination in one
    transaction.
-   Issue decreases available stock and records the recipient.
-   Return closes the correct custody record.
-   Failed transactions leave no partial stock updates.
-   Duplicate receipt submissions do not post twice.
-   Concurrent checkout attempts cannot create two active custodians.

### 14.3 End-to-End and User Acceptance Tests

At minimum, demonstrate:

1.  Register a camera and laptop.
2.  Generate and scan their QR labels.
3.  Submit and approve a camera request.
4.  Issue and return the camera.
5.  Record a damaged item and block it from issue.
6.  Receive and issue a quantity-managed item.
7.  Transfer stock between locations.
8.  Reconcile a physical stock discrepancy.
9.  Review employee assignments and overdue reports.
10. Confirm that unauthorized roles cannot access restricted functions.

## 15. MVP Production Release Gates

Production release must not depend solely on completion of the roadmap.

1.  Warehouse, IT, production, and management representatives approve
    pilot workflows and access roles.
2.  Critical business rules pass unit and integration tests.
3.  No unresolved critical or high security findings remain.
4.  Concurrent issue, transfer, and receipt tests demonstrate data
    integrity.
5.  Pilot asset and stock records are reconciled against verified
    physical or source records.
6.  Backup restoration is demonstrated in the target or representative
    environment.
7.  Logs, health checks, deployment, and rollback procedures are
    documented.
8.  Pilot users complete UAT and receive basic operating guidance.
9.  A named operational owner and support contact are agreed.
10. Hosting, data access, retention, and go-live arrangements are
    approved.

## 16. Post-MVP Roadmap

Advanced features should be added only after core workflows are stable
and users have generated reliable operational data.

### Phase 2: Expanded Operations

-   Full purchase requisition and purchase-order approval.
-   Supplier management and vendor service history.
-   Partial procurement receiving and invoice references.
-   Multiple warehouses and inter-warehouse transfers.
-   Advanced maintenance scheduling and repair-cost tracking.
-   Equipment kits with component-level reservation and partial return.
-   Warranty reminders and asset lifecycle reporting.
-   Advanced exports and management analytics.
-   Company SSO, HR, email, or ERP integrations where approved.

### Phase 3: Governed AI Assistance

**AI Inventory Assistant**

-   Natural-language questions about authorized asset, stock, and
    movement records.
-   Read-only access through approved application queries.
-   Answers link to the source records used.
-   Role and department permissions are enforced before data is
    returned.
-   AI queries and access are logged.

**Invoice and Document Extraction**

-   Extract candidate item, supplier, serial number, quantity, and price
    fields.
-   Show confidence and validation warnings.
-   Require human review before creating or posting records.

**Demand Forecasting**

-   Analyze historical consumption of suitable consumables.
-   Compare forecasts against a simple baseline.
-   Display the historical period and method used.
-   Present reorder suggestions as advisory only.

**AI safety requirements**

-   AI must not directly update stock balances, issue assets, approve
    requests, purchase goods, or dispose of assets.
-   AI must not execute unrestricted SQL.
-   AI tools must enforce the same permissions as ordinary application
    features.
-   Organizational data may only be processed through an approved
    provider and approved data-handling arrangement.
-   Human confirmation remains required for operational changes.

## 17. Risks and Mitigation

  -----------------------------------------------------------------------
  Risk                    Impact                  Mitigation
  ----------------------- ----------------------- -----------------------
  Unclear warehouse       High                    Validate real examples
  workflows                                       and exception cases
                                                  before finalizing
                                                  requirements

  Inaccurate legacy asset High                    Sample import,
  records                                         deduplication, tagging
                                                  and physical
                                                  verification

  Mixing serialized       High                    Separate domain models
  assets with quantity                            and business rules
  stock                                           

  Inconsistent stock      High                    Controlled posting
  balances                                        service, transactions
                                                  and concurrency tests

  Unauthorized access     High                    Deny by default,
                                                  server-side policies
                                                  and
                                                  privilege-escalation
                                                  tests

  Scope growth            High                    Maintain an MVP backlog
                                                  and move optional
                                                  features to later
                                                  phases

  Limited historical data Medium                  Defer forecasting until
  for AI                                          sufficient verified
                                                  records exist

  AI privacy or accuracy  High                    Approved read-only
  issues                                          tools, access controls,
                                                  human review and audit
                                                  logs

  Limited user adoption   Medium                  Involve warehouse and
                                                  production users in
                                                  demonstrations and UAT

  Deployment or recovery  High                    Test staging
  failure                                         deployment, backups,
                                                  restoration and
                                                  rollback
  -----------------------------------------------------------------------

## 18. Assumptions and Decisions Requiring Confirmation

This proposal is a planning baseline. The following must be confirmed
before implementation:

-   Which warehouse or operational site will be used for the first
    pilot?
-   Which broadcast equipment categories should be included first?
-   Which IT assets are managed by the same warehouse team?
-   Which consumables are issued by quantity?
-   Who can request, approve, issue, return, and adjust inventory?
-   Are employee and department records available for import?
-   Is there an existing asset-tag or inventory-number convention?
-   Are QR labels sufficient, or is dedicated barcode/RFID hardware
    required?
-   What hosting, database, backup, and identity standards does Nagorik
    TV require?
-   Are email or messaging notifications permitted?
-   What data can be used in external AI services, if AI is approved
    later?
-   Who will own the application after the pilot?

No existing internal process, system, integration, or approval structure
should be assumed until confirmed by an authorized stakeholder.

## 19. Final Recommendation

NIAWMS should be developed as a **reliable asset and warehouse
operations system first, and an AI-enhanced platform later**.

The MVP should concentrate on five outcomes:

1.  Know what equipment and stock the organization has.
2.  Know where each asset or stock quantity is located.
3.  Know who has custody of each issued asset.
4.  Know how stock and equipment move through the organization.
5.  Know whether the information is accurate, authorized, and auditable.

The recommended architecture is a modular monolith with Clean
Architecture boundaries. The proposed delivery plan is a 13-week MVP
roadmap for a suitably staffed small team, followed by a controlled
pilot and subsequent enhancements.

A straightforward employee experience should sit on top of explicit
domain rules, reliable transactions, strong access control, and a
testable codebase. This provides a realistic foundation for a
production-oriented internal system without overengineering the first
release.

------------------------------------------------------------------------

**Document control:** Version 1.1 --- MVP Revision\
**Prepared for:** NIAWMS project planning and requirements discussion\
**Approval status:** Proposed; organizational validation required
