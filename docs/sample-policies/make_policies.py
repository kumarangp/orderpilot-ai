"""Builds four short, fictional policy PDFs for the OrderPilot RAG demo."""
import sys
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import getSampleStyleSheet, ParagraphStyle
from reportlab.lib.units import mm
from reportlab.platypus import SimpleDocTemplate, Paragraph, Spacer, PageBreak

OUT = sys.argv[1]
styles = getSampleStyleSheet()
H1 = ParagraphStyle("h1", parent=styles["Heading1"], fontSize=18, spaceAfter=4)
H2 = ParagraphStyle("h2", parent=styles["Heading2"], fontSize=13, spaceBefore=10, spaceAfter=4)
BODY = ParagraphStyle("b", parent=styles["BodyText"], fontSize=10.5, leading=14.5, spaceAfter=6)
NOTE = ParagraphStyle("n", parent=BODY, fontSize=9, textColor="#666666")

DOCS = {
    "Returns Policy.pdf": ("Returns Policy", "Version 3.2 · effective 1 January 2016", [
        ("1. Purpose", "This policy explains when Wide World Importers accepts returns from wholesale customers, how returned goods are inspected, and how credits are issued. It applies to all customers buying on account or by card."),
        ("2. Who can return goods", "Any customer with an active account may request a return. Returns must be requested by the customer's purchasing contact named on the order. Returns cannot be requested for orders that have not yet been invoiced; those orders can be changed or cancelled instead by contacting the order team."),
        ("3. Return windows", "3.1 Standard goods may be returned within 30 days of the delivery date. The goods must be unused, in their original packaging, and the request must quote the invoice number.<br/><br/>3.2 Goods that arrive damaged may be claimed within 60 days of the delivery date. Photos of the damage and of the outer packaging are required with the claim.<br/><br/>3.3 Goods that are faulty in use (for example, a USB device that stops working) may be returned within 12 months of delivery under the manufacturer warranty."),
        "PAGEBREAK",
        ("4. Items that cannot be returned", "4.1 Personalised or custom-printed items, including printed mugs and branded packaging made to order.<br/><br/>4.2 Novelty food items, including chilli chocolates and confectionery, for hygiene reasons.<br/><br/>4.3 Clearance items sold at 40% or more below list price."),
        ("5. Restocking fee", "Change-of-mind returns with a total value above $1,000 carry a 15% restocking fee. Damaged and faulty goods never carry a restocking fee."),
        ("6. Credits and refunds", "6.1 Approved returns are credited to the customer's account and applied to the next invoice within 7 business days of the goods being received at the warehouse.<br/><br/>6.2 Customers paying by card are refunded to the same card within 10 business days.<br/><br/>6.3 Return shipping is paid by the customer for change-of-mind returns and by Wide World Importers for damaged or faulty goods."),
        ("7. How to request a return", "Email returns@wideworldimporters.example with the order number, the invoice number, the items and quantities, and the reason. The returns team replies within 2 business days with a return authorisation number, which must be written on the outside of every box."),
    ]),
    "Shipping and Delivery SOP.pdf": ("Shipping and Delivery SOP", "Standard operating procedure · version 2.0", [
        ("1. Order cut-off", "Orders confirmed by 2:00 pm (local warehouse time) on a business day are picked the same day. Orders confirmed later are picked the next business day."),
        ("2. Delivery times", "2.1 Standard delivery: 3 to 5 business days within the continental United States.<br/><br/>2.2 Express delivery: next business day for orders confirmed before the cut-off, available for an additional charge of $25 per order.<br/><br/>2.3 Alaska and Hawaii: 7 to 10 business days by standard delivery only."),
        ("3. Shipping charges", "Orders with a value of $500 or more ship free by standard delivery. Orders below $500 are charged a flat $35 per order. Express charges always apply in addition."),
        "PAGEBREAK",
        ("4. Backorders", "When an item is out of stock, the available items ship and the rest is placed on backorder. The customer is informed on the day the order is picked. Backordered items ship as soon as stock arrives, at no extra shipping charge. Customers may cancel backordered lines at any time before they ship."),
        ("5. Late orders", "An order that has not been invoiced 5 business days after its order date is treated as late. The order team must contact the customer, give a new expected delivery date, and record the reason on the order."),
        ("6. Delivery problems", "Shortages or visible damage must be reported within 2 business days of delivery so that the carrier can be claimed against. Damaged goods are then handled under section 3.2 of the Returns Policy."),
    ]),
    "Customer Credit Terms.pdf": ("Customer Credit Terms", "Finance policy · version 4.1", [
        ("1. Payment terms", "Customers buying on account pay invoices within 30 days of the invoice date (net 30). Customers with a buying group agreement (for example Tailspin Toys and Wingtip Toys) pay within 45 days (net 45)."),
        ("2. Credit limits for new customers", "New customers start with a credit limit of $5,000 for their first 6 months. Orders that would take the outstanding balance above the limit need approval from the credit team before they are confirmed."),
        ("3. Credit limit reviews", "After 6 months of on-time payments, a customer may request a higher limit. The credit team reviews payment history, order volume and any overdue invoices, and replies within 5 business days. Limits are reviewed again every 12 months."),
        "PAGEBREAK",
        ("4. Overdue accounts", "4.1 Invoices more than 15 days overdue trigger a reminder email to the customer's billing contact.<br/><br/>4.2 Accounts with any invoice more than 60 days overdue are placed on hold: no new orders are confirmed until the balance is paid.<br/><br/>4.3 Late payment interest of 1.5% per month may be charged on balances more than 60 days overdue."),
        ("5. Early payment discount", "Customers who pay an invoice in full within 10 days of the invoice date may deduct 2% from that invoice."),
        ("6. Credits from returns", "Credits for approved returns are applied to the next invoice, as described in section 6.1 of the Returns Policy."),
    ]),
    "Supplier Onboarding SOP.pdf": ("Supplier Onboarding SOP", "Purchasing procedure · version 1.4", [
        ("1. Who must be onboarded", "Every new supplier must complete onboarding before the first purchase order is placed. Onboarding is owned by the purchasing team."),
        ("2. Required documents", "2.1 Company registration and tax identification number.<br/><br/>2.2 Bank account details on the supplier's letterhead, verified by a call-back to a known phone number.<br/><br/>2.3 Product safety certificates for every toy or electronic item supplied.<br/><br/>2.4 A signed copy of the Supplier Code of Conduct."),
        ("3. Approval", "A supplier is approved when all documents are received and checked. Approval takes up to 10 business days. Suppliers with a first-year spend expected above $100,000 also need sign-off from the purchasing manager."),
        "PAGEBREAK",
        ("4. Lead times and reorder levels", "Each stock item records its supplier lead time. The reorder level for an item is set to cover expected sales during the lead time plus two weeks of safety stock. The warehouse team reviews items below their reorder level every Monday and raises purchase orders for them."),
        ("5. Supplier performance", "Suppliers are reviewed every 6 months on on-time delivery, quality issues and invoice accuracy. A supplier with on-time delivery below 85% for two reviews in a row is placed on an improvement plan."),
    ]),
}

for file_name, (title, subtitle, sections) in DOCS.items():
    doc = SimpleDocTemplate(f"{OUT}/{file_name}", pagesize=A4, leftMargin=22 * mm, rightMargin=22 * mm,
                            topMargin=20 * mm, bottomMargin=20 * mm, title=title, author="Wide World Importers (sample)")
    story = [Paragraph(title, H1), Paragraph(subtitle, NOTE),
             Paragraph("Fictional sample document for the OrderPilot AI demo. Not a real company policy.", NOTE),
             Spacer(1, 6)]
    for item in sections:
        if item == "PAGEBREAK":
            story.append(PageBreak())
            continue
        heading, body = item
        story += [Paragraph(heading, H2), Paragraph(body, BODY)]
    doc.build(story)
    print("wrote", file_name)
