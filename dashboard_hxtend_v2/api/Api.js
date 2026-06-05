import {Global} from '../config/Global';
export const fetchData = async ({ url, method, body }) => {
    try {
        var myHeaders = new Headers();
        myHeaders.append('Content-Type', 'application/json');
        myHeaders.append('Access-Control-Allow-Origin', '*');
        var requestOptions = {
            method: method,
            headers: myHeaders,
            body: JSON.stringify(body),
            redirect: 'follow'
        };
        
        if (method == "GET" || method == "get") {
            var requestOptions = {
                method: method,
                headers: myHeaders,
                redirect: 'follow'
            };
        }
        var fetchd = await fetch(Global.url + url, requestOptions);
        const data = await fetchd.json();
        return data;
    } catch (error) {
        console.log(error, 'error fetch');
        return;
    }
}
