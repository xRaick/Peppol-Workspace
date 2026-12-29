package lu.company.peppol;

import java.io.ByteArrayInputStream;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.Base64;
import java.util.Locale;
import javax.xml.XMLConstants;
import javax.xml.parsers.DocumentBuilderFactory;
import com.helger.phive.api.executorset.ValidationExecutorSetRegistry;
import com.helger.phive.api.execute.ValidationExecutionManager;
import com.helger.phive.api.result.ValidationResultList;
import com.helger.phive.api.validity.IValidityDeterminator;
import com.helger.phive.xml.source.IValidationSourceXML;
import com.helger.phive.xml.source.ValidationSourceXML;
import com.helger.phive.peppol.PeppolValidation2026_05;

/** Local, network-independent validation. One base64 XML input, one JSON report. */
public final class Validator {
    public static void main(String[] args) throws Exception {
        final byte[] encoded=System.in.readNBytes(70_000_001);
        if(encoded.length>70_000_000)throw new IllegalArgumentException("Document is too large");
        final byte[] bytes=Base64.getDecoder().decode(new String(encoded,StandardCharsets.US_ASCII).trim());
        final var factory=DocumentBuilderFactory.newInstance();factory.setNamespaceAware(true);
        factory.setFeature("http://apache.org/xml/features/disallow-doctype-decl",true);
        factory.setFeature("http://xml.org/sax/features/external-general-entities",false);
        factory.setFeature("http://xml.org/sax/features/external-parameter-entities",false);
        factory.setAttribute(XMLConstants.ACCESS_EXTERNAL_DTD,"");factory.setAttribute(XMLConstants.ACCESS_EXTERNAL_SCHEMA,"");
        final var document=factory.newDocumentBuilder().parse(new ByteArrayInputStream(bytes));
        final String kind=document.getDocumentElement().getLocalName();
        if(!kind.equals("Invoice")&&!kind.equals("CreditNote"))throw new IllegalArgumentException("Only Invoice and CreditNote roots are allowed");
        final var registry=new ValidationExecutorSetRegistry<IValidationSourceXML>();PeppolValidation2026_05.init(registry);
        final var coordinate=kind.equals("Invoice")?PeppolValidation2026_05.VID_OPENPEPPOL_INVOICE_UBL_V3:PeppolValidation2026_05.VID_OPENPEPPOL_CREDIT_NOTE_UBL_V3;
        final var executor=registry.getOfID(coordinate);
        final ValidationResultList results=ValidationExecutionManager.executeValidation(IValidityDeterminator.<IValidationSourceXML>createDefault(),executor,ValidationSourceXML.create("document.xml",document));
        final var issues=new ArrayList<String>();
        for(final var layer:results)for(final var error:layer.getErrorList()){
            issues.add("{\"severity\":"+quote(error.getErrorLevel().toString())+",\"code\":"+quote(error.getErrorID())+",\"message\":"+quote(error.getErrorText(Locale.ENGLISH))+",\"location\":"+quote(String.valueOf(error.getErrorLocation()))+"}");
        }
        System.out.print("{\"valid\":"+results.containsNoError()+",\"ruleVersion\":\"Peppol BIS Billing 3.0.21 / 2026.5; PHIVE rules 4.6.3\",\"issues\":["+String.join(",",issues)+"]}");
    }
    private static String quote(String input){
        if(input==null)return "\"\"";final StringBuilder out=new StringBuilder("\"");
        for(char c:input.toCharArray()){switch(c){case '"':out.append("\\\"");break;case '\\':out.append("\\\\");break;case '\n':out.append("\\n");break;case '\r':out.append("\\r");break;case '\t':out.append("\\t");break;default:if(c<32)out.append(String.format("\\u%04x",(int)c));else out.append(c);}}
        return out.append('"').toString();
    }
}
